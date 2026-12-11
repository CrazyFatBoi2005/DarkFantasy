using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Spatial blockout for the accepted two-storey bunker. The current conveyor runtime is retained.</summary>
    public static class LowerBunkerPass
    {
        public const string RootName="Lower bunker | north bypass and south shift";
        const string Arch="Assets/Game/Art/FranksFarmArchitecture/";
        const string Art="Assets/Game/Art/FranksConveyor/";
        const string Output="output/franks-lower-bunker";
        const string Legacy="Conveyor | Lower intake split stations";
        const string Freight="07 | Rune freight room";
        const string Barn="06 | Workers barn below";
        const string Rails="08 | Conveyor rails and pens";
        static readonly float[] Cells={-8.9f,-1.7f,5.5f,12.7f,19.9f};
        static readonly string[] PreservedNames={"Wayfinding destination | first forest bend","Distant castle and long bridge | 2D backdrop"};
        static readonly FarmAction[] Actions={FarmAction.StartDelivery,FarmAction.Inspect,FarmAction.Operator,FarmAction.Release,FarmAction.Catalogue,FarmAction.Clerk};
        public readonly struct View
        {
            public readonly string name;
            public readonly Vector3 feet,look;
            public View(string n,Vector3 p,Vector3 t){name=n;feet=p;look=t;}
        }

        /// <summary>Offsets from the existing lower lift landing. Positions represent player feet.</summary>
        public static View[] Viewpoints()=>new[]{
            new View("01-lift-exit",V(0,0,4.1f),V(.1f,1.45f,7.5f)),
            new View("02-north-vault",V(5.5f,0,7.6f),V(21,1.6f,7.6f)),
            new View("03-east-turn",V(30,0,8),V(30,1.5f,25)),
            new View("04-east-rest",V(34,0,23),V(37.2f,1.05f,25.7f)),
            new View("05-east-store",V(33.9f,0,34.2f),V(37.5f,1.15f,36.7f)),
            new View("06-south-work-and-pens",V(17.5f,0,44.8f),V(5.5f,2.3f,23)),
            new View("07-bridge-over-water",V(8,0,35.3f),V(-4,-1.35f,26)),
            new View("08-west-feed-service-camera",V(-15.05f,3.55f,33.2f),V(-10.5f,4.75f,32.48f)),
            new View("09-group-one-booth",V(-10.8f,3.55f,37.8f),V(-10.6f,4.8f,33)),
            new View("10-south-observer-glass",V(15.2f,0,48.4f),V(16.5f,1.75f,54.6f))
        };

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Lower Bunker Layout")]
        public static void Apply()
        {
            FenceSceneMigration.RequireLegacyScene();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Saved, idle FranksConveyor Edit Mode is required.");
            var roots=scene.GetRootGameObjects();
            if(roots.Any(g=>g.name==RootName)){Debug.Log("[DarkFantasy] Lower bunker already installed; run Audit.");return;}
            var rig=new Rig(scene);
            var before=Snapshot(rig);
            var changes=Moved(rig);
            string folder=Art+"LowerBunker_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(folder);Directory.CreateDirectory(Output);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,folder+"/Before.unity",true))throw new IOException("Cannot write pre-install scene backup.");
            File.WriteAllLines(Output+"/protected-before.txt",before);
            File.WriteAllLines(Output+"/planned-moves-before.txt",changes);
            var mats=new Materials(folder);
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Install accepted lower bunker architecture");
            try
            {
                var root=Group(null,RootName);root.position=rig.Bottom;
                var approach=Group(root,"01 | Closed lift bypass and old barn branch");
                var east=Group(root,"02 | East rest and dry storage");
                var hall=Group(root,"03 | Water hall and two tiers of pens");
                var booth=Group(root,"04 | Southwest barred inspection booth");
                var work=Group(root,"05 | South work deck and bridge");
                var observer=Group(root,"06 | South inaccessible observer room");
                int retired=RetireOld(rig);
                BuildApproach(approach,mats);
                BuildEast(east,mats);
                BuildHall(hall,mats,rig);
                BuildBooth(booth,mats);
                BuildWork(work,mats);
                BuildObserver(observer,mats);
                MoveExisting(rig,mats,root);
                Physics.SyncTransforms();
                var after=Snapshot(rig);
                if(!before.SequenceEqual(after))throw new InvalidOperationException("Protected lift/barn/user transform or sorting references changed.");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                File.WriteAllLines(Output+"/planned-moves-after.txt",Moved(rig));
                WriteAudit(rig,root,true,$"Install retired {retired} exact legacy objects. Backup: {folder}/Before.unity");
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Lower bunker architecture installed. Review, save and verify native traversal.");
            }
            catch{Undo.RevertAllDownToGroup(undo);throw;}
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Audit Lower Bunker Layout")]
        static void AuditMenu()=>Debug.Log(Audit());

        public static string Audit()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath)throw new InvalidOperationException("Open FranksConveyor.");
            var rig=new Rig(scene);
            var root=scene.GetRootGameObjects().Single(r=>r.name==RootName).transform;
            string baseline=Output+"/protected-before.txt";
            bool matched=File.Exists(baseline) && File.ReadAllLines(baseline).SequenceEqual(Snapshot(rig));
            return WriteAudit(rig,root,matched,File.Exists(baseline)?"Compared saved pre-install signature.":"No pre-install signature available.");
        }

        static string WriteAudit(Rig r,Transform root,bool matched,string summary)
        {
            var rows=new List<string>{DateTime.UtcNow.ToString("O"),summary,
                $"Protected original transforms, freight endpoints and serialized sorting references exact match: {matched}.",
                $"Lower {r.Bottom:F3}; upper {r.Top:F3}. Existing lift call at x=+2 stays inside the throat. Old barn branch is west of the junction, local z≈7.6.",
                $"Built colliders={root.GetComponentsInChildren<Collider>().Length}; lights={root.GetComponentsInChildren<Light>().Length}.",
                "Lower tier uses existing 5 dock/gate/release objects. Upper tier is visual reserve; no upper dock or classification logic.",
                "Existing prototype still uses indexed control/actions. No gameplay changes to role locks, 3/5 second shutter, wrong-manifest return or automatic Y; not proof of approved shift loop.",
                "Capture feet and look target below are world coordinates. 08 is a staged service-zone camera, not a player access route.",
                "Native CC access and current sorting interaction require Play verification."};
            Physics.SyncTransforms();
            int rays=0,leaks=0;
            foreach(float x in new[]{-14.55f,-12.7f,-10.65f,-8.65f,-6.78f})
            foreach(float z in new[]{35.13f,36.1f,39.7f,42.65f})
            foreach(float y in new[]{4.75f,5.09f,5.39f})
            foreach(float pen in Cells)
            {
                rays++;
                if(!Physics.Linecast(r.Bottom+V(x,y,z),r.Bottom+V(pen+.95f,2.72f,26.05f),~0,QueryTriggerInteraction.Ignore))leaks++;
            }
            rows.Add($"Static lines from sampled inspection-room eyes to lower pen plates: {rays}, unobstructed={leaks}. Not exhaustive movement or render proof.");
            foreach(var v in Viewpoints())rows.Add($"{v.name}: feet={(v.feet+r.Bottom):F3} look={(v.look+r.Bottom):F3}");
            foreach(var a in Actions)rows.Add($"{a}: {r.Control[a].transform.position:F3}");
            Directory.CreateDirectory(Output);
            string file=Output+"/native-audit.txt";File.WriteAllLines(file,rows);return file;
        }

        static void BuildApproach(Transform g,Materials m)
        {
            // Keep the existing lift call button at x=+2 on the accessible side of the throat.
            Floor(g,"Lift to junction",.53f,0,3.14f,6.40f,3.96f,m.Stone);
            Floor(g,"North bypass",14.9f,0,6.40f,8.80f,32.30f,m.Stone);
            Floor(g,"East bypass",30,0,8.80f,42.60f,2.40f,m.Stone);
            Floor(g,"Old barn access bridge",-1.625f,0,6.40f,8.80f,.75f,m.Stone);
            WallX(g,"North retaining masonry | west of lift",-3.95f,-1.35f,6.15f,0,3.2f,.52f,m.Stone);
            WallX(g,"North retaining masonry | east of lift",2.35f,31.52f,6.15f,0,3.2f,.52f,m.Stone);
            WallX(g,"North bypass | blind hall wall",1.36f,28.8f,9.05f,0,3.3f,.52f,m.Stone);
            WallX(g,"Old barn branch | rear masonry",-4.10f,-1.36f,9.05f,0,3.3f,.52f,m.Stone);
            WallZ(g,"Lift throat west",-1.70f,3.18f,6.16f,0,3.1f,.43f,m.Stone);
            WallZ(g,"Lift throat east",2.69f,3.18f,6.16f,0,3.1f,.43f,m.Stone);
            WallZ(g,"East bypass | opaque internal wall",28.55f,8.8f,42.5f,0,3.45f,.46f,m.Stone);
            foreach(var span in new[]{(8.7f,17.6f),(20.1f,30.3f),(32.9f,47.8f)})
                WallZ(g,"East bypass | outer wall",31.47f,span.Item1,span.Item2,0,3.35f,.45f,m.Stone);
            Block(g,"North corridor | blocked sky",V(13.75f,3.34f,7.6f),V(35.5f,.52f,3.42f),m.Stone);
            Block(g,"Lift throat ceiling",V(.48f,3.32f,4.85f),V(4.83f,.53f,3.6f),m.Stone);
            Block(g,"East corridor | blocked sky",V(30,3.4f,27.4f),V(3.49f,.56f,40.7f),m.Stone);
            for(int i=0;i<9;i++)Vault(g,m, V(2.35f+i*3.02f,0,7.6f),90,i);
            for(int i=0;i<11;i++)Vault(g,m,V(30,0,10.2f+i*3.40f),0,i+11);
            RoughX(g,m,-3.6f,-1.39f,6.45f,0,2.8f,17);
            RoughX(g,m,2.39f,31.1f,6.45f,0,2.8f,19);
            RoughX(g,m,1.5f,28.6f,8.76f,0,2.8f,31);
            RoughZ(g,m,28.80f,9.4f,42.1f,0,2.8f,43);
            DoorFrame(g,m,V(0,0,4.1f),0,"Recessed sealed-stone lift frame");
            DoorFrame(g,m,V(30,0,42.8f),0,"Recessed stone frame to working deck");
            Lamp(g,"Junction light",V(-.7f,2.12f,7.3f),5.0f,1.25f);
            Lamp(g,"North turn | weak task light",V(28.7f,2.25f,8.7f),4.7f,1.2f);
            Lamp(g,"East passage | weak threshold light",V(30.65f,2.13f,31.9f),4.2f,1.25f);
            Label(g,m,"СТАРЫЙ САРАЙ ←",V(-.5f,1.65f,8.61f),180,2.2f);
        }

        static void BuildEast(Transform g,Materials m)
        {
            Floor(g,"East rest slab",35.2f,0,16.1f,27.7f,8.0f,m.Stone);
            Floor(g,"Dry stores slab",35.2f,0,29.4f,39.6f,8.0f,m.Stone);
            foreach(var z in new[]{16.08f,27.76f,29.36f,39.62f})
                WallX(g,"East room return wall",31.35f,39.22f,z,0,3.25f,.44f,m.Stone);
            WallZ(g,"East room outside",39.20f,16.0f,39.7f,0,3.3f,.62f,m.Stone);
            Block(g,"Old black vault backing",V(35.35f,3.22f,21.85f),V(8.05f,.49f,12.03f),m.Stone);
            Block(g,"Stores roof",V(35.35f,3.22f,34.5f),V(8.05f,.49f,10.60f),m.Stone);
            for(int i=0;i<4;i++)
            {
                float z=19.1f+i*2.0f;
                Block(g,"Old sleeping boards",V(37.8f,.38f,z),V(1.94f,.20f,.85f),m.Wood);
                Block(g,"Thin blanket",V(38.04f,.52f,z),V(1.45f,.10f,.78f),m.Cloth,false);
                foreach(float x in new[]{37.07f,38.56f})Block(g,"Bunk trestle",V(x,.17f,z),V(.19f,.35f,.62f),m.Wood,false);
            }
            FitRestBench(Block(g,"Rest bench",V(33.15f,.36f,25.4f),V(2.34f,.7f,.51f),m.Wood));
            for(int i=0;i<3;i++)
            {
                Block(g,"Store crates",V(37.5f-i*.93f,.33f,37.9f),V(.72f,.67f,.74f),m.Wood);
                Block(g,"Dry shelf",V(38.15f,.34f+i*.55f,33.4f),V(.82f,.12f,3.95f),m.Wood);
            }
            Lamp(g,"Rest room lamp",V(35.65f,1.95f,25.5f),4.65f,1.25f);
            Label(g,m,"ОТДЫХ",V(31.24f,2.45f,18.8f),90,2.2f);
            Label(g,m,"КЛАДОВАЯ",V(31.24f,2.45f,31.5f),90,2.1f);
        }

        internal static void FitRestBench(Transform bench)
        {
            const string sourcePath = "Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/Bench.fbx";
            const string art = Art + "Straight Dock/";
            const string meshPath = art + "Rest bench fitted oak.asset";
            var oldBox = bench.GetComponent<BoxCollider>();
            if (!oldBox) return;
            var oak = AssetDatabase.LoadAssetAtPath<Material>(art + "Mine timber/Carved bunk furniture atlas.mat");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (!source || !oak) throw new InvalidOperationException("Missing bench source or bunk furniture material.");

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (!mesh)
            {
                var sourceRoot = source.transform;
                var sourceMesh = source.GetComponentsInChildren<MeshFilter>().Single();
                // Keep the FBX's import orientation and trim-sheet coordinates on the fitted copy.
                var basis = Matrix4x4.TRS(Vector3.zero, sourceRoot.localRotation, sourceRoot.localScale)
                    * sourceRoot.worldToLocalMatrix * sourceMesh.transform.localToWorldMatrix;
                var points = sourceMesh.sharedMesh.vertices.Select(basis.MultiplyPoint3x4).ToArray();
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var point in points) bounds.Encapsulate(point);
                var size = new Vector3(2.34f, .46f, .51f);
                var scale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
                var foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                mesh = new Mesh { name = "Rest bench fitted oak" };
                mesh.CombineMeshes(new[]
                {
                    new CombineInstance
                    {
                        mesh = sourceMesh.sharedMesh,
                        transform = Matrix4x4.Scale(scale) * Matrix4x4.Translate(-foot) * basis
                    }
                });
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            var floor = bench.localPosition;
            floor.y = 0f;
            var filter = bench.GetComponent<MeshFilter>();
            var renderer = bench.GetComponent<MeshRenderer>();
            Undo.RecordObjects(new Object[] { bench, filter, renderer }, "Fit the rest room bench");
            bench.localPosition = floor;
            bench.localScale = Vector3.one;
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = oak;
            Undo.DestroyObjectImmediate(oldBox);
            Undo.AddComponent<MeshCollider>(bench.gameObject).sharedMesh = mesh;
        }

        static void BuildHall(Transform g,Materials m,Rig rig)
        {
            Block(g,"Cistern water",V(6,-2.55f,27),V(43,.04f,37.5f),m.Water,false);
            WallZ(g,"Rough west shell",-16.8f,15.7f,51, -2.7f,10.1f,.85f,m.Stone);
            WallX(g,"North vault backing",-10.7f,28.5f,9.50f,-2.7f,10.1f,.82f,m.Stone);
            WallZ(g,"North wall return beside preserved barn",-10.7f,9.45f,15.75f,-2.7f,10.1f,.69f,m.Stone);
            WallX(g,"Northwest masonry beyond preserved barn",-16.9f,-10.7f,15.75f,-2.7f,10.1f,.75f,m.Stone);
            WallZ(g,"East high shell",28.18f,9.2f,42.5f,-2.7f,10.1f,.72f,m.Stone);
            Block(g,"High black cistern roof",V(5.8f,7.42f,26.0f),V(45.72f,.65f,34.0f),m.Stone);
            for(int i=0;i<Cells.Length;i++)
            {
                float x=Cells[i];
                for(int j=0;j<2;j++)
                {
                    float h=j*3.55f;
                    var pen=Group(g,$"Pen {i+1} | {(j==0?"working lower cell":"closed upper reserve")}");
                    Block(pen,"Wet structural deck",V(x,h-.22f,22.05f),V(6.6f,.44f,7.0f),m.Stone);
                    Block(pen,"Closed iron cell back",V(x,h+1.43f,18.64f),V(6.63f,2.86f,.23f),m.Iron);
                    foreach(float s in new[]{-1f,1f})
                    {
                        Block(pen,"Closed iron side",V(x+s*3.23f,h+1.43f,22.05f),V(.24f,2.86f,7),m.Iron);
                        Block(pen,"Masonry bearing shoulder",V(x+s*3.10f,h-.4f,24.5f),V(.39f,1.03f,.65f),m.Stone);
                    }
                    Block(pen,"Dark cell ceiling",V(x,h+2.96f,22.05f),V(6.65f,.26f,7.04f),m.Iron);
                    foreach(float offset in new[]{-2.55f,2.55f})
                        Block(pen,"Opaque side of working face",V(x+offset,h+1.43f,25.53f),V(1.56f,2.86f,.21f),m.Iron);
                    if(j==1)
                        Block(pen,"Unassigned upper cell sealed",V(x,h+1.45f,25.53f),V(3.62f,2.90f,.23f),m.Iron);
                    BarredFace(pen,m,x,h,25.89f,3.75f,2.91f);
                    if(j==0)
                    {
                        Label(pen,m,(i+1).ToString("00"),V(x+.95f,h+2.72f,26.05f),180,3.45f);
                        Block(pen,"Wet masonry bearing",V(x,-1.51f,20.3f),V(3.95f,2.63f,.62f),m.Stone);
                    }
                }
            }
            Floor(g,"Rail bed over water",5.5f,-.17f,26.1f,30.4f,35.9f,m.Stone);
            foreach(float z in new[]{26.65f,29.8f})
                Block(g,"Worn rail line",V(5.65f,.04f,z),V(35.6f,.14f,.13f),m.Iron,false);
            Floor(g,"West dark feed deck",-13.0f,3.55f,29.2f,34.4f,7.1f,m.Stone);
            WallZ(g,"West feed return screen",-16.1f,29.15f,35.35f,3.55f,3.7f,.56f,m.Stone);
            WallX(g,"Back of deep feed mouth",-16.35f,-7.85f,29.1f,3.5f,3.7f,.51f,m.Stone);
            Block(g,"Feed black canopy",V(-12.2f,7.12f,32.2f),V(9.2f,.49f,6.84f),m.Stone);
            Block(g,"Feed hood east return",V(-7.85f,5.44f,32.26f),V(.45f,3.8f,5.8f),m.Stone);
            // Beyond the parked carriage, this dark pocket wall catches the downward
            // sightline to the lower numbered plates even while the carriage is elsewhere.
            WallX(g,"Inspection pocket | blind dark backing",-13.55f,-8.05f,30.59f,1.22f,5.97f,.27f,m.StoneDark);
            foreach(float z in new[]{30.97f,33.95f})
                Block(g,"Dark feed guide rails",V(-13,3.58f,z),V(7.1f,.12f,.12f),m.Iron,false);
            Lamp(g,"Cistern distant marker",V(5.5f,4.2f,24.1f),6.1f,.72f);
        }

        static void BuildBooth(Transform g,Materials m)
        {
            Floor(g,"Raised inspection booth floor",-10.65f,3.55f,34.7f,44.30f,8.9f,m.Stone);
            WallZ(g,"Booth west | blind",-15.25f,34.4f,44.42f,3.5f,3.4f,.48f,m.Stone);
            WallZ(g,"Booth east | blind",-6.04f,34.4f,44.42f,3.5f,3.4f,.48f,m.Stone);
            WallX(g,"Booth south | blind return",-15.2f,-9.42f,44.38f,3.5f,3.41f,.48f,m.Stone);
            WallX(g,"Booth south | stair jamb",-7.14f,-5.98f,44.38f,3.5f,3.41f,.48f,m.Stone);
            WallX(g,"Booth window | west shield",-15.25f,-12.30f,34.44f,3.5f,3.4f,.49f,m.Stone);
            WallX(g,"Booth window | east shield",-8.90f,-6.03f,34.44f,3.5f,3.4f,.49f,m.Stone);
            Block(g,"Barred inspection sill",V(-10.6f,3.91f,34.44f),V(3.46f,.82f,.48f),m.Stone);
            Block(g,"Barred inspection lintel",V(-10.6f,6.42f,34.44f),V(3.52f,1.08f,.48f),m.Stone);
            BarredFace(g,m,-10.6f,4.25f,34.45f,3.44f,1.69f);
            Block(g,"Inspection booth ceiling",V(-10.65f,6.89f,39.45f),V(9.72f,.47f,10.40f),m.Stone);
            // Short wooden/stone steps use 16 cm maximum rises; visual wear stays out of the collision tread.
            const int steps=23;
            for(int i=0;i<steps;i++)
            {
                float top=3.55f*(i+1)/steps;
                Block(g,"Worn stone stair tread",V(-8.27f,top*.5f,51.03f-i*.3f),V(2.16f,top,.322f),m.Stone);
            }
            foreach(float x in new[]{-9.52f,-7.04f})
                Block(g,"Stair blind side",V(x,2.35f,47.10f),V(.26f,4.68f,5.60f),m.Stone);
            Block(g,"Stair enclosure cap",V(-8.27f,6.91f,47.6f),V(2.78f,.34f,7.08f),m.Stone);
            DoorFrame(g,m,V(-8.27f,3.55f,44.03f),0,"Booth etched stone jamb");
            // A 1.88 × 2.82 × .23 m stowed leaf fits along the blind interior wall,
            // over .7 m away from the real staircase opening. The anchor has no collision.
            var stowed=Group(g,"Accent anchor | stowed door leaf");
            stowed.localPosition=V(-11.09f,3.55f,43.97f);
            stowed.localRotation=Quaternion.identity;
            Block(g,"Inspection shallow stand",V(-10.6f,4.1f,35.48f),V(2.1f,1.02f,.54f),m.Wood);
            Lamp(g,"One booth work light",V(-10.9f,5.67f,35.9f),4.5f,1.60f);
            Label(g,m,"1 · ОСМОТР",V(-12.7f,5.36f,34.73f),180,2.05f);
        }

        static void BuildWork(Transform g,Materials m)
        {
            Floor(g,"South task platform",7.95f,0,42.60f,51.62f,46.8f,m.Stone);
            Floor(g,"Narrow cistern bridge",8,0,31.5f,42.60f,3.10f,m.Wood);
            foreach(float x in new[]{6.43f,9.57f})
            {
                RailZ(g,m,x,31.6f,42.65f,0);
                Block(g,"Bridge footing",V(x,-1.52f,35.4f),V(.4f,2.75f,.6f),m.Stone);
                Block(g,"Bridge footing",V(x,-1.52f,39.55f),V(.4f,2.75f,.6f),m.Stone);
            }
            RailX(g,m,6.43f,9.57f,31.5f,0);
            RailX(g,m,-15.40f,6.43f,42.57f,0);RailX(g,m,9.57f,28.65f,42.57f,0);
            WallZ(g,"South working deck west wall",-15.52f,42.5f,52.45f,0,4.6f,.52f,m.Stone);
            WallZ(g,"South working deck east wall",31.50f,43.1f,52.48f,0,4.6f,.52f,m.Stone);
            Block(g,"South dark vault backing",V(8,6.65f,47.6f),V(47.3f,.55f,11.0f),m.Stone);
            Block(g,"Routing worktable",V(16.2f,.52f,46.8f),V(3.85f,1.01f,1.08f),m.Wood);
            Lamp(g,"South dispatch lamp",V(16.25f,2.55f,46.7f),6.0f,1.78f);
            Label(g,m,"2 · МАРШРУТ",V(17.4f,1.9f,45.9f),180,2.55f);
        }

        static void BuildObserver(Transform g,Materials m)
        {
            Floor(g,"Observer interior footing",13.75f,0,51.62f,57.15f,19.5f,m.Stone);
            WallX(g,"Observer solid rear wall",4,23.5f,57.14f,0,4.6f,.51f,m.Stone);
            WallZ(g,"Observer closed west end",4,51.50f,57.25f,0,4.6f,.51f,m.Stone);
            WallZ(g,"Observer closed east end",23.5f,51.50f,57.25f,0,4.6f,.51f,m.Stone);
            WallX(g,"South outer bulkhead west",-15.7f,4.1f,51.64f,0,4.7f,.69f,m.Stone);
            WallX(g,"South outer bulkhead east",23.4f,31.7f,51.64f,0,4.7f,.69f,m.Stone);
            Block(g,"Observer overhead seal",V(13.75f,4.55f,54.42f),V(20.1f,.53f,6.15f),m.Stone);
            WallX(g,"Observer stone sill",3.9f,23.61f,51.65f,0,.82f,.68f,m.Stone);
            WallX(g,"Observer stone header",3.9f,23.61f,51.65f,3.26f,1.40f,.66f,m.Stone);
            Block(g,"Continuous sealed observer glass",V(13.75f,2.04f,51.64f),V(19.66f,2.47f,.10f),m.Glass);
            for(int i=0;i<8;i++)Block(g,"Glass iron mullion",V(4.02f+i*2.79f,2.05f,51.58f),V(.13f,2.50f,.20f),m.Iron,false);
            Block(g,"Observer desk silhouette",V(15.1f,.53f,55.25f),V(3.0f,1.06f,.9f),m.Wood);
            var shade=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            shade.name="Observer | inaccessible silhouette placeholder";
            shade.transform.SetParent(g,false);shade.transform.localPosition=V(15.45f,1.14f,56.02f);shade.transform.localScale=V(.50f,.91f,.44f);
            shade.GetComponent<MeshRenderer>().sharedMaterial=m.Iron;Object.DestroyImmediate(shade.GetComponent<Collider>());
            Undo.RegisterCreatedObjectUndo(shade,"Set observer silhouette");
            Lamp(g,"One weak lamp behind glass",V(16.85f,2.02f,55.6f),3.65f,.66f);
        }

        static void MoveExisting(Rig r,Materials m,Transform root)
        {
            for(int i=0;i<Cells.Length;i++)
            {
                Move(r.Docks[i],r.Bottom+(i==0?V(-10.6f,3.55f,32.48f):V(Cells[i],0,27.95f)));
                Move(r.Releases[i],r.Bottom+V(Cells[i],0,22.3f));
                var gate=r.Gates[i];
                Undo.RecordObject(gate,"Fit existing dynamic pen gate");
                gate.SetPositionAndRotation(r.Bottom+V(Cells[i],1.43f,25.53f),Quaternion.identity);
                gate.localScale=V(3.62f,2.86f,.22f);
                SetMaterial(gate,m.Iron);
            }
            Move(r.Platform,r.Docks[0].position);
            foreach(Transform t in r.Platform)
                if(t.name=="Rune cage bar" || t.name=="Rune cage crown" || t.name=="Carriage deck" ||
                    t.name=="Moving load marker" || t.name=="Load marker arm")Retire(t.gameObject);
            var shell=Group(r.Platform,"Bunker | enclosed cargo shell on existing carriage");
            Block(shell,"Opaque cargo floor",V(0,.12f,0),V(3.32f,.24f,3.30f),m.Iron,false);
            Block(shell,"Opaque cargo roof",V(0,2.70f,0),V(3.32f,.17f,3.30f),m.Iron,false);
            foreach(float s in new[]{-1f,1f})
            {
                Block(shell,"Opaque cargo side",V(s*1.61f,1.41f,0),V(.12f,2.55f,3.30f),m.Iron,false);
                Block(shell,"Closed cargo shutter",V(0,1.41f,s*1.59f),V(3.23f,2.55f,.15f),m.Iron,false);
            }
            Block(shell,"Recessed cargo rune",V(-.93f,1.28f,1.675f),V(.11f,.39f,.018f),m.Rune,false);

            var position=new Dictionary<FarmAction,Vector3>{
                [FarmAction.StartDelivery]=V(11.65f,1.14f,46.2f),[FarmAction.Inspect]=V(-10.55f,4.72f,35.12f),
                [FarmAction.Operator]=V(-9.10f,4.65f,35.45f),[FarmAction.Release]=V(-12.05f,4.63f,35.46f),
                [FarmAction.Catalogue]=V(15.18f,1.27f,46.10f),[FarmAction.Clerk]=V(17.35f,1.27f,46.1f)
            };
            foreach(var a in Actions){Move(r.Control[a].transform,r.Bottom+position[a]);SetMaterial(r.Control[a].transform,m.Iron);}
            var first=Label(root,m,"НЕТ ГРУЗА",V(-10.61f,5.75f,34.72f),180,1.65f);
            var second=Label(root,m,"НЕТ ГРУЗА",V(16.21f,1.68f,45.93f),180,1.65f);
            Undo.AddComponent<ConveyorLoadBoard>(root.gameObject).Configure(r.Sorting,first,second);
        }

        static int RetireOld(Rig r)
        {
            int count=0;
            void Disable(GameObject go){if(go.activeSelf){Retire(go);count++;}}
            Disable(r.Legacy);
            var keepNames=new HashSet<string>{"Pier oak plank","Pier pile","Safety rail","Lamp bracket","Lamp glow","Warm pool","Large river fish silhouette"};
            foreach(Transform t in r.Cavern.transform)
                if(keepNames.Contains(t.name) && t.position.z>=r.Bottom.z+3.38f && t.position.z<=r.Bottom.z+84)
                    Disable(t.gameObject);
            // Old decorative cavern outcrops may reach into the new east rooms or bypass.
            // Only the original rock prefabs intersecting those defined volumes are retired.
            Bounds Box(Vector3 center,Vector3 size)=>new Bounds(r.Bottom+center,size);
            var corridor=Box(V(30,1.48f,25.7f),V(2.42f,2.94f,34.6f));
            var rooms=Box(V(35.1f,1.48f,27.9f),V(7.85f,2.94f,23.4f));
            foreach(Transform t in r.Cavern.transform)
                if(t.name=="Rock_Medium_2" || t.name=="Rock_Medium_3")
                {
                    var rr=t.GetComponentsInChildren<Renderer>().Where(renderer=>renderer.enabled).ToArray();
                    if(rr.Any(renderer=>renderer.bounds.Intersects(corridor)||renderer.bounds.Intersects(rooms)))Disable(t.gameObject);
                }
            var railNames=new HashSet<string>{"Pen pile","Cage bars","Cell partition","Cell roof","Conveyor rail left","Conveyor rail right",
                "Operator booth floor","Blind operator screen","Operator rear screen","Lamp bracket","Lamp glow","Warm pool"};
            foreach(Transform t in r.RailsRoot.transform)
            {
                if(railNames.Contains(t.name)||t.name.StartsWith("Pen floor ",StringComparison.Ordinal))Disable(t.gameObject);
                if(t.TryGetComponent<TMP_Text>(out var sign) &&
                    (new[]{"1","2","3","4","5"}.Contains(sign.text) || sign.text.StartsWith("НАВИГАТОР\n",StringComparison.Ordinal) ||
                    sign.text.StartsWith("УПРАВЛЯЮЩИЙ\n",StringComparison.Ordinal)))Disable(t.gameObject);
            }
            foreach(var t in r.All.Where(t=>t.parent && t.parent.name=="03 | Lower intake - equipment samples" &&
                (t.name=="Meshy crate and lever | inspection floor equipment" || t.name=="Meshy rollers | routing floor equipment")))
                Disable(t.gameObject);
            return count;
        }

        sealed class Rig
        {
            public readonly GameObject FreightRoot,BarnRoot,RailsRoot,Legacy,Cavern;
            public readonly Transform[] All,Docks,Releases,Gates;
            public readonly Transform Platform;
            public readonly RuneFreightLift Lift;
            public readonly ConveyorSorting Sorting;
            public readonly Dictionary<FarmAction,ConveyorInteraction> Control;
            public readonly Vector3 Bottom,Top;
            public Rig(Scene scene)
            {
                var roots=scene.GetRootGameObjects();
                GameObject R(string name)=>roots.Single(t=>t.name==name);
                FreightRoot=R(Freight);BarnRoot=R(Barn);RailsRoot=R(Rails);Legacy=R(LowerBunkerPass.Legacy);Cavern=R("05 | Cavern and narrow working pier");
                All=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
                Lift=FreightRoot.GetComponentsInChildren<RuneFreightLift>(true).Single();
                Sorting=RailsRoot.GetComponentsInChildren<ConveyorSorting>(true).SingleOrDefault() ??
                    roots.SelectMany(g=>g.GetComponentsInChildren<ConveyorSorting>(true)).Single();
                var lift=new SerializedObject(Lift);Bottom=lift.FindProperty("lower").vector3Value;Top=lift.FindProperty("upper").vector3Value;
                if(Vector3.Distance(Bottom,V(0,-26,89.5f))>.12f)throw new InvalidOperationException("Lower lift anchor changed; inspect before layout.");
                var so=new SerializedObject(Sorting);
                Transform[] Read(string n)
                {
                    var p=so.FindProperty(n);
                    return Enumerable.Range(0,p.arraySize).Select(i=>p.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray();
                }
                Platform=so.FindProperty("platform").objectReferenceValue as Transform;
                Docks=Read("docks");Releases=Read("releasePoints");Gates=Read("gates");
                if(!Platform || new[]{Docks,Releases,Gates}.Any(a=>a.Length!=5 || a.Any(t=>!t || !t.IsChildOf(RailsRoot.transform))))
                    throw new InvalidOperationException("Expected original five sorting anchors and their references.");
                Control=RailsRoot.GetComponentsInChildren<ConveyorInteraction>(true).Where(c=>Actions.Contains(c.Action)).ToDictionary(c=>c.Action);
                if(Control.Count!=Actions.Length)throw new InvalidOperationException("Expected all six prototype intake actions.");
            }
        }

        static string[] Snapshot(Rig r)
        {
            var rows=new List<string>();
            foreach(var t in r.FreightRoot.GetComponentsInChildren<Transform>(true)
                .Concat(r.BarnRoot.GetComponentsInChildren<Transform>(true))
                .Concat(PreservedNames.Select(n=>r.All.Single(t=>t.name==n))))
                rows.Add("protected "+Pose(t));
            rows.Sort(StringComparer.Ordinal);
            rows.Add($"lift endpoints {r.Bottom:R} {r.Top:R}");
            rows.Add("sorting "+Id(r.Sorting));rows.Add("platform "+Id(r.Platform));
            foreach(var a in r.Docks.Concat(r.Releases).Concat(r.Gates))rows.Add("anchor "+Id(a));
            foreach(var a in Actions)rows.Add("action "+a+" "+Id(r.Control[a]));
            var so=new SerializedObject(r.Sorting);var animals=so.FindProperty("animals");
            for(int i=0;i<animals.arraySize;i++)
                rows.Add("animal "+Id(animals.GetArrayElementAtIndex(i).FindPropertyRelative("visual").objectReferenceValue));
            return rows.ToArray();
        }
        static string[] Moved(Rig r)=>r.Docks.Concat(r.Releases).Concat(r.Gates).Append(r.Platform)
            .Concat(Actions.Select(a=>r.Control[a].transform)).Select(Pose).ToArray();
        static string Id(Object o)=>o?GlobalObjectId.GetGlobalObjectIdSlow(o).ToString():"null";
        static string Pose(Transform t)=>$"{t.name} {Id(t)} parent={Id(t.parent)} world={t.position:R} {t.rotation:R} local={t.localPosition:R} {t.localRotation:R} scale={t.localScale:R}";

        sealed class Materials
        {
            public readonly Material Stone,StoneDark,Wood,Iron,Rune,Water,Cloth,Glass;
            public readonly TMP_FontAsset Font;
            public Materials(string folder)
            {
                var baseStone=Need<Material>(Arch+"Damp_foundation_stone.mat");
                Stone=Shade(baseStone,new Color(.51f,.48f,.46f),folder+"/WetStone.mat");
                StoneDark=Shade(baseStone,new Color(.35f,.33f,.32f),folder+"/DeepStone.mat");
                Wood=Need<Material>(Arch+"Old_oak.mat");Iron=Need<Material>(Arch+"Black_iron.mat");
                Rune=Need<Material>(Art+"Cold_rune.mat");Water=Need<Material>(Art+"Cavern_water.mat");
                Cloth=Need<Material>(Arch+"Faded_red_cloth.mat");Font=Need<TMP_FontAsset>(Art+"ConveyorLabels.asset");
                var glass=new Material(baseStone.shader){name="Smoked damp observer glass"};
                glass.SetColor("_BaseColor",new Color(.24f,.30f,.31f,.26f));glass.SetFloat("_Surface",1);
                glass.SetFloat("_Blend",0);glass.SetFloat("_ZWrite",0);glass.SetFloat("_Cull",0);
                glass.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);glass.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");glass.SetOverrideTag("RenderType","Transparent");glass.renderQueue=3000;
                glass.SetShaderPassEnabled("ShadowCaster",false);AssetDatabase.CreateAsset(glass,folder+"/ObserverGlass.mat");Glass=glass;
            }
            static Material Shade(Material source,Color scale,string path)
            {
                var m=new Material(source){name=Path.GetFileNameWithoutExtension(path)};
                if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",m.GetColor("_BaseColor")*scale);
                m.SetTextureScale("_BaseMap",new Vector2(2.4f,2.4f));
                AssetDatabase.CreateAsset(m,path);return m;
            }
        }

        static void Vault(Transform g,Materials m,Vector3 p,float yaw,int seed)
        {
            var arch=Group(g,"Weathered vault rib "+seed);
            arch.localPosition=p;arch.localRotation=Quaternion.Euler(0,yaw,0);
            for(int i=0;i<9;i++)
            {
                float theta=(i+.5f)*Mathf.PI/9;
                float x=Mathf.Cos(theta)*1.32f,y=1.69f+Mathf.Sin(theta)*1.24f;
                float jitter=Mathf.Sin((seed*9+i)*2.04f);
                var b=Block(arch,"Uneven arch stone",V(x,y+jitter*.028f,jitter*.025f),V(.46f,.26f,.33f+jitter*.08f),i%4==0?m.StoneDark:m.Stone,false);
                b.localRotation=Quaternion.Euler(0,0,theta*Mathf.Rad2Deg-90+jitter*3.5f);
            }
            foreach(float s in new[]{-1f,1f})
                Block(arch,"Short vault masonry spring",V(s*1.29f,.84f,0),V(.29f,1.73f,.40f),m.StoneDark,false);
        }
        static void RoughX(Transform g,Materials m,float a,float b,float z,float y,float height,int seed)
        {
            for(int row=0;row<4;row++)
            {
                int i=0;for(float x=a+(row%2)*.46f;x<b; )
                {
                    float noise=Mathf.Sin((seed+i+row*21)*2.41f);
                    float w=Mathf.Min(1.12f+.31f*noise,b-x);if(w<.08f)break;
                    var t=Block(g,"Rough masonry face",V(x+w*.5f,y+height*(row+.5f)/4+.025f*noise,z),
                        V(w-.035f,height/4-.08f,.09f+.034f*noise),i%5==0?m.StoneDark:m.Stone,false);
                    t.localRotation=Quaternion.Euler(0,0,noise*1.25f);
                    x+=w;i++;
                }
            }
        }
        static void RoughZ(Transform g,Materials m,float x,float a,float b,float y,float height,int seed)
        {
            var frame=Group(g,"Irregular east wall stone faces");
            frame.localPosition=V(x,0,0);frame.localRotation=Quaternion.Euler(0,90,0);
            RoughX(frame,m,-b,-a,0,y,height,seed);
        }
        static void DoorFrame(Transform g,Materials m,Vector3 p,float yaw,string name)
        {
            var root=Group(g,name);root.localPosition=p;root.localRotation=Quaternion.Euler(0,yaw,0);
            foreach(float s in new[]{-1f,1f})
            {
                Block(root,"Open passage stone shoulder",V(s*1.27f,1.26f,0),V(.30f,2.52f,.42f),m.StoneDark);
                Block(root,"Cold seam in stone",V(s*1.125f,1.19f,-.215f),V(.023f,.47f,.022f),m.Rune,false);
            }
            Block(root,"Heavy carved head stone",V(0,2.63f,0),V(2.83f,.31f,.49f),m.StoneDark);
        }
        static void BarredFace(Transform g,Materials m,float x,float y,float z,float width,float height)
        {
            int n=Mathf.CeilToInt(width/.32f);
            for(int i=0;i<=n;i++)
                Block(g,"Fixed retention bars",V(x-width*.5f+width*i/n,y+height*.5f,z),V(.075f,height,.080f),m.Iron);
            foreach(float h in new[]{.17f,.81f})
                Block(g,"Iron cross strap",V(x,y+height*h,z),V(width,.073f,.086f),m.Iron,false);
        }
        static void RailX(Transform g,Materials m,float a,float b,float z,float y)
        {
            Block(g,"Old bridge upper rail",V((a+b)/2,y+.90f,z),V(b-a,.14f,.15f),m.Wood);
            Block(g,"Old bridge lower rail",V((a+b)/2,y+.40f,z),V(b-a,.12f,.12f),m.Wood);
            for(float x=a;x<=b;x+=1.70f)Block(g,"Old bridge pin",V(x,y+.47f,z),V(.15f,1.03f,.15f),m.Wood,false);
        }
        static void RailZ(Transform g,Materials m,float x,float a,float b,float y)
        {
            Block(g,"Old bridge upper rail",V(x,y+.90f,(a+b)/2),V(.15f,.14f,b-a),m.Wood);
            Block(g,"Old bridge lower rail",V(x,y+.40f,(a+b)/2),V(.12f,.12f,b-a),m.Wood);
            for(float z=a;z<=b;z+=1.70f)Block(g,"Old bridge pin",V(x,y+.47f,z),V(.15f,1.03f,.15f),m.Wood,false);
        }
        static TMP_Text Label(Transform parent,Materials m,string text,Vector3 p,float yaw,float size)
        {
            var t=Group(parent,"Bunker label | "+text);t.localPosition=p;t.localRotation=Quaternion.Euler(0,yaw,0);
            var label=Undo.AddComponent<TextMeshPro>(t.gameObject);
            label.font=m.Font;label.text=text;label.fontSize=size;label.alignment=TextAlignmentOptions.Center;
            label.textWrappingMode=TextWrappingModes.NoWrap;label.rectTransform.sizeDelta=new Vector2(4,1.4f);
            label.color=new Color(.69f,.64f,.51f);return label;
        }
        static void Lamp(Transform g,string n,Vector3 p,float range,float power)
        {
            var t=Group(g,n);t.localPosition=p;
            var l=Undo.AddComponent<Light>(t.gameObject);l.type=LightType.Point;l.range=range;l.intensity=power;
            l.color=new Color(1,.69f,.39f);l.shadows=LightShadows.None;
        }
        static void Move(Transform t,Vector3 p){Undo.RecordObject(t,"Move existing lower conveyor anchor");t.position=p;}
        static void SetMaterial(Transform t,Material material)
        {
            foreach(var r in t.GetComponents<Renderer>()){Undo.RecordObject(r,"Fit lower control material");r.sharedMaterial=material;}
        }
        static void Retire(GameObject g){Undo.RecordObject(g,"Retire exact old lower layout object");g.SetActive(false);}
        static void Floor(Transform g,string n,float x,float y,float z0,float z1,float width,Material m)=>
            Block(g,n,V(x,y-.20f,(z0+z1)/2),V(width,.40f,z1-z0),m);
        static void WallX(Transform g,string n,float x0,float x1,float z,float y,float h,float d,Material m)=>
            Block(g,n,V((x0+x1)/2,y+h/2,z),V(x1-x0,h,d),m);
        static void WallZ(Transform g,string n,float x,float z0,float z1,float y,float h,float d,Material m)=>
            Block(g,n,V(x,y+h/2,(z0+z1)/2),V(d,h,z1-z0),m);
        static Transform Block(Transform g,string n,Vector3 p,Vector3 size,Material m,bool collision=true)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;go.transform.SetParent(g,false);
            go.transform.localPosition=p;go.transform.localScale=size;go.GetComponent<MeshRenderer>().sharedMaterial=m;
            if(!collision)Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            Undo.RegisterCreatedObjectUndo(go,"Build lower bunker shell");
            return go.transform;
        }
        static Transform Group(Transform parent,string n)
        {
            var g=new GameObject(n);g.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(g,"Group lower bunker");return g.transform;
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static T Need<T>(string path) where T:Object=>AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);
    }
}
