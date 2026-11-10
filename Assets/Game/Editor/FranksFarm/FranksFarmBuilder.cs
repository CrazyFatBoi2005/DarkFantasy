using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;

namespace DarkFantasy.EditorTools
{
    // Owns only the new farm scene and its dedicated blockout assets.
    public static class FranksFarmBuilder
    {
        public const string ScenePath = "Assets/Game/Scenes/FranksFarm.unity";
        const string AssetRoot = "Assets/Game/Art/FranksFarmBlockout";
        static Transform group;
        static Material stone, floor, wood, grass, path, foliage, wool, dark, gold;
        static readonly List<GameObject> upper = new List<GameObject>();
        static int meshIndex;

        [MenuItem("Dark Fantasy/Franks Farm/Create Initial Blockout")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop play mode first.");
            if (File.Exists(ScenePath)) { Debug.Log("[FranksFarm] Existing scene preserved. Open it to edit."); return; }
            Directory.CreateDirectory(AssetRoot + "/Meshes");
            Directory.CreateDirectory("Assets/Game/Scenes");
            AssetDatabase.Refresh();
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode && string.IsNullOrEmpty(previous.path) ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                meshIndex = 0; upper.Clear();
                stone=Mat("Stone",new Color(.29f,.31f,.32f)); floor=Mat("Floor",new Color(.33f,.25f,.18f));
                wood=Mat("Timber",new Color(.20f,.12f,.075f)); grass=Mat("ForestGround",new Color(.12f,.17f,.13f));
                path=Mat("Trail",new Color(.38f,.32f,.23f)); foliage=Mat("Foliage",new Color(.07f,.13f,.12f));
                wool=Mat("Wool",new Color(.65f,.62f,.51f)); dark=Mat("Dark",new Color(.075f,.07f,.065f));
                gold=Mat("Landmark",new Color(.9f,.56f,.15f));
                Environment(); House(); Furnish(); Courtyard(); Player();
                var sun=new GameObject("Moon | directional light").AddComponent<Light>();
                sun.type=LightType.Directional; sun.color=new Color(.59f,.70f,.85f);sun.intensity=.8f;
                sun.transform.rotation=Quaternion.Euler(48,-35,0);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight=new Color(.24f,.28f,.34f);
                RenderSettings.fog=true; RenderSettings.fogColor=new Color(.13f,.18f,.22f);
                RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=45;RenderSettings.fogEndDistance=155;
                Physics.SyncTransforms(); Validate();
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene,ScenePath); AssetDatabase.SaveAssets();
                Capture();
                Debug.Log("[FranksFarm] CREATED: forest, 40x30m two-storey house, stairs, courtyard, 50 sheep placeholders. Saved " + ScenePath);
            }
            finally
            {
                if(previous.IsValid() && previous.isLoaded)
                { SceneManager.SetActiveScene(previous); EditorSceneManager.CloseScene(scene,true); }
            }
        }
        [MenuItem("Dark Fantasy/Franks Farm/Open Blockout")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(0,3,15), Quaternion.Euler(45,0,0), 50);
        }
        static Material Mat(string name,Color color)
        {
            string p=AssetRoot+"/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m!=null)return m;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new InvalidOperationException("URP Lit shader missing");
            m=new Material(shader){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.05f);
            AssetDatabase.CreateAsset(m,p);return m;
        }
        static void Group(string name,bool upstairs=false)
        {
            group=new GameObject(name).transform;if(upstairs)upper.Add(group.gameObject);
        }
        static GameObject Box(string name,Vector3 p,Vector3 size,Material m,bool collision=true)
        {
            var pb=ShapeGenerator.GenerateCube(PivotLocation.Center,size);var go=pb.gameObject;go.name=name;
            go.transform.SetParent(group);go.transform.position=p;
            pb.ToMesh();pb.Refresh();
            var mesh=UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            AssetDatabase.CreateAsset(mesh,AssetRoot+"/Meshes/"+(meshIndex++).ToString("D4")+".asset");
            UnityEngine.Object.DestroyImmediate(pb);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            foreach(var col in go.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(col);
            if(collision){var col=go.AddComponent<BoxCollider>();col.size=size;}
            go.GetComponent<Renderer>().sharedMaterial=m;return go;
        }
        static GameObject Primitive(string name,PrimitiveType type,Vector3 p,Vector3 size,Material mat,bool collision=false)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(group);
            go.transform.position=p;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
            if(!collision)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }
        static void Label(string text,Vector3 p,float size=.35f)
        {
            var go=new GameObject("Marker | "+text);go.transform.SetParent(group);go.transform.position=p;
            go.transform.rotation=Quaternion.Euler(0,180,0);var t=go.AddComponent<TextMesh>();
            t.text=text;t.characterSize=size;t.fontSize=48;t.anchor=TextAnchor.MiddleCenter;t.color=new Color(1,.8f,.42f);
            go.GetComponent<MeshRenderer>().enabled=false; // Authoring markers only, not floating gameplay UI.
        }
        static void Lamp(Vector3 p,float range=9)
        {
            Box("Lantern",p,new Vector3(.25f,.45f,.25f),gold,false);
            var l=new GameObject("Warm practical light").AddComponent<Light>();l.transform.SetParent(group);l.transform.position=p;
            l.type=LightType.Point;l.range=range;l.intensity=3;l.color=new Color(1,.66f,.32f);l.shadows=LightShadows.None;
        }
        // Wall along X or Z, with a 2.4m wide, 3m high opening.
        static void WallX(string n,float x1,float x2,float z,float y,float? door=null)
        {
            if(!door.HasValue){Box(n,new Vector3((x1+x2)/2,y+2,z),new Vector3(x2-x1,4,.35f),stone);return;}
            float d=door.Value;
            if(d-1.2f>x1)Box(n+" L",new Vector3((x1+d-1.2f)/2,y+2,z),new Vector3(d-1.2f-x1,4,.35f),stone);
            if(d+1.2f<x2)Box(n+" R",new Vector3((d+1.2f+x2)/2,y+2,z),new Vector3(x2-d-1.2f,4,.35f),stone);
            Box(n+" lintel",new Vector3(d,y+3.55f,z),new Vector3(2.4f,.9f,.35f),wood);
        }
        static void WallZ(string n,float z1,float z2,float x,float y,float? door=null)
        {
            if(!door.HasValue){Box(n,new Vector3(x,y+2,(z1+z2)/2),new Vector3(.35f,4,z2-z1),stone);return;}
            float d=door.Value;
            if(d-1.2f>z1)Box(n+" L",new Vector3(x,y+2,(z1+d-1.2f)/2),new Vector3(.35f,4,d-1.2f-z1),stone);
            if(d+1.2f<z2)Box(n+" R",new Vector3(x,y+2,(d+1.2f+z2)/2),new Vector3(.35f,4,z2-d-1.2f),stone);
            Box(n+" lintel",new Vector3(x,y+3.55f,d),new Vector3(.35f,.9f,2.4f),wood);
        }
        static readonly Vector3[] Trail={new Vector3(0,0,-100),new Vector3(13,0,-84),new Vector3(15,0,-68),new Vector3(-10,0,-51),new Vector3(-13,0,-32),new Vector3(0,0,-14),new Vector3(0,0,0)};
        static void Environment()
        {
            Group("01 Forest and winding approach");
            Box("Ground",new Vector3(0,-.5f,-20),new Vector3(150,1,190),grass);
            for(int i=0;i<Trail.Length-1;i++)
            {
                var a=Trail[i];var b=Trail[i+1];var v=b-a;
                var go=Box("Trail segment "+i,(a+b)/2+Vector3.up*.025f,new Vector3(4.8f,.05f,v.magnitude+.5f),path,false);
                go.transform.rotation=Quaternion.LookRotation(v);
                Lamp(a+new Vector3(2.7f,2.4f,0),7);
            }
            Primitive("Portal clearing",PrimitiveType.Cylinder,new Vector3(0,.04f,-100),new Vector3(15,.04f,15),path);
            Box("Portal left",new Vector3(-2,2.6f,-104),new Vector3(.8f,5.2f,.8f),stone);
            Box("Portal right",new Vector3(2,2.6f,-104),new Vector3(.8f,5.2f,.8f),stone);
            Box("Portal lintel",new Vector3(0,5.4f,-104),new Vector3(4.8f,.8f,1),stone);
            Label("FOREST PORTAL / START",new Vector3(0,4,-103.4f));
            Box("Instruction board placeholder",new Vector3(4,1.8f,-99),new Vector3(2.4f,1.6f,.2f),wood);
            var random=new System.Random(418);
            for(int i=0;i<190;i++)
            {
                float x=(float)random.NextDouble()*112-56,z=(float)random.NextDouble()*108-110;
                var p=new Vector3(x,0,z);bool close=false;
                for(int j=0;j<Trail.Length-1;j++){var a=Trail[j];var v=Trail[j+1]-a;float t=Mathf.Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude);if(Vector3.Distance(p,a+t*v)<6)close=true;}
                if(close||Vector3.Distance(p,Trail[0])<10||z>-6)continue;
                float h=7+(float)random.NextDouble()*6;
                Primitive("Tree trunk "+i,PrimitiveType.Cylinder,p+Vector3.up*h*.4f,new Vector3(.65f,h*.4f,.65f),wood,true);
                Primitive("Tree crown "+i,PrimitiveType.Sphere,p+Vector3.up*h*.85f,new Vector3(5,h*.6f,5),foliage);
            }
        }
        static void House()
        {
            Group("02 House - ground floor");
            Box("Ground floor slab",new Vector3(0,-.15f,15),new Vector3(40,.3f,30),floor);
            WallX("Front facade",-20,20,0,0,0);WallX("Rear facade",-20,20,30,0,0);
            WallZ("West facade",0,30,-20,0);WallZ("East facade",0,30,20,0);
            for(int i=0;i<3;i++)WallZ("West corridor rooms "+i,i*10,(i+1)*10,-4,0,i*10+5);
            WallX("Letter dining partition",-20,-4,10,0,-12);WallX("Dining kitchen partition",-20,-4,20,0,-12);
            WallZ("Tools hall partition",0,15,9,0,7);WallZ("Store hall partition",15,30,9,0,24);
            WallX("Tools store partition",9,20,15,0,14);
            // Twenty-five 18cm rises; a matching ceiling aperture keeps head clearance.
            for(int i=0;i<25;i++)Box("Stair tread "+i,new Vector3(6,(i+1)*.09f,4+(i+.5f)*.48f),new Vector3(3,(i+1)*.18f,.48f),wood);
            Box("Stair side rail west",new Vector3(4.35f,3,10),new Vector3(.12f,.15f,13),wood,false).transform.rotation=Quaternion.Euler(-20.56f,0,0);
            Label("COURTYARD DOOR / LOCK PROTOTYPE PENDING",new Vector3(0,3.1f,29.7f),.18f);
            Box("Rear door visual placeholder - passable for blockout",new Vector3(1.05f,1.5f,30),new Vector3(.15f,3,.15f),gold,false);
            Lamp(new Vector3(-2,2.8f,-1));Lamp(new Vector3(0,3.3f,7));Lamp(new Vector3(0,3.3f,24));
            Group("03 House - upper floor",true);
            Box("Upper slab west",new Vector3(-7.85f,4.35f,15),new Vector3(24.3f,.3f,30),floor);
            Box("Upper slab east",new Vector3(13.85f,4.35f,15),new Vector3(12.3f,.3f,30),floor);
            Box("Upper slab stair front",new Vector3(6,4.35f,1.8f),new Vector3(3.4f,.3f,3.6f),floor);
            Box("Upper slab stair rear",new Vector3(6,4.35f,23),new Vector3(3.4f,.3f,14),floor);
            WallX("Upper front",-20,20,0,4.5f);WallX("Upper rear",-20,20,30,4.5f);
            WallZ("Upper west",0,30,-20,4.5f);WallZ("Upper east",0,30,20,4.5f);
            WallX("Nursery gallery",-20,4.3f,17,4.5f,-10);WallZ("Nursery landing",0,17,4.3f,4.5f);
            WallX("South room gallery",7.7f,20,17,4.5f,14);WallZ("South room landing",0,17,7.7f,4.5f);
            WallX("Storage gallery",-20,7,22,4.5f,-10);WallZ("Bedroom partition",22,30,7,4.5f);
            WallX("Bedroom entrance",7,20,22,4.5f,16);
            Box("Frank bedroom closed door",new Vector3(16,6,22),new Vector3(2.35f,3,.25f),wood);
            for(float z=5;z<16;z+=3)Box("Stair guard post",new Vector3(4.15f,5,z),new Vector3(.12f,1,.12f),wood);
            Box("Stair guard rail",new Vector3(4.15f,5.5f,10),new Vector3(.12f,.12f,12),wood);
            Lamp(new Vector3(-7,7.5f,20));Lamp(new Vector3(13,7.5f,20));
            Label("FRANK / SNORING PLACEHOLDER",new Vector3(16,7.7f,21.7f),.16f);
            Group("04 Roof - disable for layout review",true);
            Box("Ceiling",new Vector3(0,8.75f,15),new Vector3(40,.3f,30),wood);
            var a=Box("Roof south pitch",new Vector3(0,11.5f,7),new Vector3(43,.35f,17.8f),dark,false);a.transform.rotation=Quaternion.Euler(-19,0,0);
            var b=Box("Roof north pitch",new Vector3(0,11.5f,23),new Vector3(43,.35f,17.8f),dark,false);b.transform.rotation=Quaternion.Euler(19,0,0);
            Box("Chimney",new Vector3(-15,12,25),new Vector3(2,7,2),stone);
            for(int x=-16;x<=16;x+=8)
            {
                foreach(float z in new[]{-.3f,30.3f})
                {
                    Box("Upper dark window",new Vector3(x,6.6f,z),new Vector3(1.8f,1.8f,.12f),dark,false);
                    Box("Window cross vertical",new Vector3(x,6.6f,z+(z<0?-.08f:.08f)),new Vector3(.09f,1.8f,.08f),wood,false);
                    Box("Window cross horizontal",new Vector3(x,6.6f,z+(z<0?-.08f:.08f)),new Vector3(1.8f,.09f,.08f),wood,false);
                }
            }
            // Readable structural facade rhythm, separate from room collision shell.
            for(int x=-18;x<=18;x+=6){Box("Facade beam",new Vector3(x,4.25f,-.25f),new Vector3(.24f,8.5f,.24f),wood);}
        }
        static void Table(Vector3 p,float width=3)
        {
            Box("Table top",p+Vector3.up*1.1f,new Vector3(width,.2f,1.5f),wood);
            foreach(float x in new[]{-.4f,.4f})foreach(float z in new[]{-.55f,.55f})Box("Table leg",p+new Vector3(width*x,.5f,z),new Vector3(.15f,1,.15f),wood);
        }
        static void Furnish()
        {
            Group("05 Ground-floor story and interaction placeholders");
            Label("LETTER / BROKEN TABLE",new Vector3(-12,2.8f,8),.23f);
            var broken=Box("Broken tabletop",new Vector3(-13,.6f,5),new Vector3(3,.2f,1.5f),wood);broken.transform.rotation=Quaternion.Euler(0,0,22);
            Box("Letter - optional lore placeholder",new Vector3(-12.5f,1.05f,5),new Vector3(.5f,.02f,.65f),wool,false);
            Table(new Vector3(-12,0,15),5);Label("DINING",new Vector3(-12,3,18));
            Table(new Vector3(-12,0,25),4);Label("KITCHEN",new Vector3(-12,3,28));
            for(int i=0;i<4;i++)Primitive("Animal remains blockout",PrimitiveType.Capsule,new Vector3(-18+i*1.2f,2.1f,28),new Vector3(.5f,1,.5f),dark);
            for(int i=0;i<3;i++)Box("Knife placeholder",new Vector3(-13+i*.8f,1.25f,25),new Vector3(.1f,.08f,.7f),stone,false);
            Label("FRANK'S TOOLS",new Vector3(14,3,12));
            for(int s=0;s<3;s++)Box("Tool shelf",new Vector3(18,1+s*.85f,8),new Vector3(1.2f,.15f,8),wood);
            Primitive("Skeleton artifact placeholder",PrimitiveType.Sphere,new Vector3(17.8f,2.2f,7),Vector3.one*.6f,gold);
            Box("Bone crusher placeholder",new Vector3(17.8f,1.35f,9),new Vector3(.7f,.7f,1.1f),stone);
            Lamp(new Vector3(-12,3.4f,15));Lamp(new Vector3(-12,3.4f,25));Lamp(new Vector3(14,3.4f,8));
            Group("06 Upstairs story placeholders",true);
            Label("NURSERY / DOLLS",new Vector3(-12,7.4f,15));
            Box("Child bed",new Vector3(-15,5,9),new Vector3(2,1,3.4f),wood);
            Box("Child mattress",new Vector3(-15,5.6f,9),new Vector3(1.8f,.3f,3),wool);
            for(int i=0;i<3;i++){Primitive("Doll head "+i,PrimitiveType.Sphere,new Vector3(-10+i*.8f,5.2f,10),Vector3.one*.3f,wool);Box("Doll body "+i,new Vector3(-10+i*.8f,4.8f,10),new Vector3(.25f,.5f,.2f),wood,false);}
            Primitive("Visible key ring placeholder",PrimitiveType.Sphere,new Vector3(18,6.2f,21.65f),Vector3.one*.3f,gold);
            Box("Visible key stem placeholder",new Vector3(18,5.9f,21.65f),new Vector3(.1f,.5f,.1f),gold,false);
            Label("KEY",new Vector3(18,6.8f,21.65f),.2f);
            Box("Frank bed placeholder",new Vector3(13,5.1f,27),new Vector3(4,1.2f,4.5f),wood);
        }
        static void Fence(float x1,float x2,float z)
        {
            for(float x=x1;x<=x2;x+=2)Box("Fence post",new Vector3(x,.8f,z),new Vector3(.18f,1.6f,.18f),wood);
            for(int i=0;i<2;i++)Box("Fence rail",new Vector3((x1+x2)/2,.6f+i*.6f,z),new Vector3(x2-x1,.14f,.14f),wood);
        }
        static void Courtyard()
        {
            Group("07 Walled courtyard and animal pens");
            Box("Courtyard floor",new Vector3(0,.02f,51),new Vector3(40,.04f,42),path,false);
            Box("West perimeter",new Vector3(-20,3,51),new Vector3(.8f,6,42),stone);
            Box("East perimeter",new Vector3(20,3,51),new Vector3(.8f,6,42),stone);
            Box("Rear perimeter",new Vector3(0,3,72),new Vector3(40,6,.8f),stone);
            Fence(-19,-1.5f,57);Fence(1.5f,19,57);Fence(-19,-7,42);Fence(7,19,42);
            Label("SHEEP PEN / 50 PLACEHOLDERS",new Vector3(0,3,58),.3f);
            Primitive("Well",PrimitiveType.Cylinder,new Vector3(-7,.7f,49),new Vector3(2.6f,.7f,2.6f),stone,true);
            for(int i=0;i<50;i++)
            {
                var p=new Vector3(-16+(i%10)*3.5f,0,60+(i/10)*2.1f);
                Primitive("Sheep "+(i+1)+" body",PrimitiveType.Capsule,p+Vector3.up*.85f,new Vector3(.8f,.55f,1.15f),wool);
                Primitive("Sheep "+(i+1)+" head",PrimitiveType.Sphere,p+new Vector3(0,1.1f,.7f),new Vector3(.4f,.45f,.5f),dark);
                Box("Sheep "+(i+1)+" collision proxy",p+Vector3.up*.45f,new Vector3(.55f,.9f,.8f),dark);
            }
            Label("OTHER ANIMALS",new Vector3(-13,2.5f,40));
            Lamp(new Vector3(-17,3,34),12);Lamp(new Vector3(17,3,50),12);
            new GameObject("Wake event target - upstairs rear window (future)").transform.position=new Vector3(13,6.5f,30.4f);
        }
        static void Player()
        {
            Group("08 Walkthrough player");
            var p=new GameObject("Farm walkthrough player");p.transform.SetParent(group);p.transform.position=new Vector3(0,.05f,-98);
            var cc=p.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.3f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.25f;
            var cam=new GameObject("Main Camera");cam.tag="MainCamera";cam.transform.SetParent(p.transform);cam.transform.localPosition=new Vector3(0,1.65f,0);
            var c=cam.AddComponent<Camera>();c.nearClipPlane=.05f;c.farClipPlane=250;c.fieldOfView=75;cam.AddComponent<AudioListener>();
            var controller=p.AddComponent<DarkFantasy.FirstPersonController>();
            var so=new SerializedObject(controller);so.FindProperty("cameraPivot").objectReferenceValue=cam.transform;
            so.FindProperty("showDebugOverlay").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void Validate()
        {
            // Static spatial checks supplement, not replace, a real controller walkthrough.
            foreach(var p in new[]{new Vector3(0,0,-98),new Vector3(0,0,1),new Vector3(0,0,29),new Vector3(0,0,35),new Vector3(6,4.5f,18),new Vector3(16,4.5f,20)})
                if(!Physics.Raycast(p+Vector3.up*.15f,Vector3.down,.6f))throw new InvalidOperationException("Missing walkable floor at "+p);
            for(int i=0;i<25;i++)
            {
                var foot=new Vector3(6,(i+1)*.18f,4+(i+.5f)*.48f);
                if(Physics.CheckCapsule(foot+Vector3.up*.35f,foot+Vector3.up*1.5f,.28f))throw new InvalidOperationException("Stair headroom blocked at "+i);
            }
            var probe=new GameObject("Temporary stair walkthrough probe");
            try
            {
                probe.transform.position=new Vector3(6,.05f,2);
                var cc=probe.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.3f;
                cc.center=new Vector3(0,.9f,0);cc.stepOffset=.25f;
                Physics.SyncTransforms();
                for(int i=0;i<240;i++)cc.Move(new Vector3(0,-.08f,.075f));
                if(probe.transform.position.z<18 || probe.transform.position.y<4.3f)
                    throw new InvalidOperationException("Controller failed staircase ascent: "+probe.transform.position);
                for(int i=0;i<240;i++)cc.Move(new Vector3(0,-.08f,-.075f));
                if(probe.transform.position.z>3 || probe.transform.position.y>.2f)
                    throw new InvalidOperationException("Controller failed staircase descent: "+probe.transform.position);
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            Debug.Log("[FranksFarm] PASS: floor support, 25 headroom checks, CharacterController ascent and descent.");
        }
        public static void PolishPresentation()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            upper.Clear();
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root.name.StartsWith("03 ") || root.name.StartsWith("04 ") || root.name.StartsWith("06 "))upper.Add(root);
                foreach(var label in root.GetComponentsInChildren<TextMesh>(true))label.GetComponent<MeshRenderer>().enabled=false;
                foreach(var light in root.GetComponentsInChildren<Light>())
                    if(light.type==LightType.Directional)light.intensity=1.4f;
            }
            RenderSettings.ambientLight=new Color(.45f,.48f,.52f);
            Physics.SyncTransforms();Validate();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            Capture();
        }
        public static void OpenForReview()
        {
            PolishPresentation();
            if(SceneView.lastActiveSceneView!=null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(0,3,15),Quaternion.Euler(45,0,0),45);
            Debug.Log("[FranksFarm] READY FOR REVIEW: scene open in separate Herdr checkout.");
        }
        static void Capture()
        {
            Directory.CreateDirectory("output/franks-farm");
            var go=new GameObject("Temporary review camera");var c=go.AddComponent<Camera>();c.farClipPlane=400;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.10f,.14f,.18f);
            Shot(c,"approach",new Vector3(-8,3.2f,-23),new Vector3(0,5,10),false,0);
            bool fog=RenderSettings.fog;RenderSettings.fog=false;
            Shot(c,"overview",new Vector3(-74,100,-80),new Vector3(0,0,-12),true,90);
            foreach(var g in upper)g.SetActive(false);
            Shot(c,"ground-floor",new Vector3(0,65,15),new Vector3(0,0,15),true,25);
            foreach(var g in upper)g.SetActive(true);
            RenderSettings.fog=fog;UnityEngine.Object.DestroyImmediate(go);
        }
        static void Shot(Camera c,string name,Vector3 p,Vector3 target,bool ortho,float size)
        {
            c.transform.position=p;c.transform.LookAt(target,Vector3.forward);if(!ortho)c.transform.LookAt(target);
            c.orthographic=ortho;c.orthographicSize=size;
            var rt=new RenderTexture(1440,1000,24);var tex=new Texture2D(1440,1000,TextureFormat.RGB24,false);
            var old=RenderTexture.active;c.targetTexture=rt;c.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,1440,1000),0,0);tex.Apply();File.WriteAllBytes("output/franks-farm/"+name+".png",tex.EncodeToPNG());
            c.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
