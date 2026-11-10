using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    // Explicit request file makes this available when the MCP editor bridge is offline.
    [InitializeOnLoad]
    public static partial class FranksFarmArchitecture
    {
        const string ScenePath="Assets/Game/Scenes/FranksFarm.unity";
        const string Root="Assets/Game/Art/FranksFarmArchitecture";
        const string Output="output/franks-farm-v2";
        const string Request=Output+"/build.request";
        const string TexRoot="Assets/AssetReview/q_medieval-village-megakit/Textures_Medieval_Village_MegaKit[Standard]/";
        const string Props="Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/";
        const string Nature="Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/";
        static Transform group;
        static Material stone,plaster,wood,roof,iron,earth,trail,linen,red,gold,glass;
        static readonly Dictionary<Material,Material> converted=new Dictionary<Material,Material>();
        static readonly List<GameObject> roofs=new List<GameObject>(),upstairs=new List<GameObject>();
        static readonly List<ProBuilderMesh> meshes=new List<ProBuilderMesh>();
        static int index;
        static double nextPoll;
        static FranksFarmArchitecture(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.timeSinceStartup<nextPoll)return;
            nextPoll=EditorApplication.timeSinceStartup+2;
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(File.Exists(Output+"/inspect.request"))
            {
                File.Delete(Output+"/inspect.request");
                var lines=new List<string>();
                foreach(string path in new[]{Props+"Table_Large.fbx",Props+"Chair_1.fbx",Nature+"Pine_1.fbx"})
                {
                    var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    lines.Add(path+" rotation "+model.transform.eulerAngles+" scale "+model.transform.localScale);
                    foreach(var r in model.GetComponentsInChildren<Renderer>())foreach(var m in r.sharedMaterials)
                    {
                        if(m==null)continue;lines.Add("  "+m.name+" shader="+m.shader.name);
                        foreach(var prop in m.GetTexturePropertyNames())lines.Add("    "+prop+"="+AssetDatabase.GetAssetPath(m.GetTexture(prop)));
                    }
                }
                File.WriteAllLines(Output+"/inspection.txt",lines);
            }
            if(File.Exists("output/franks-farm-v3/upgrade.request"))
            {
                File.Delete("output/franks-farm-v3/upgrade.request");
                try{UpgradeFarm();File.WriteAllText("output/franks-farm-v3/complete.txt","Upgrade saved and validated.");}
                catch(Exception e){File.WriteAllText("output/franks-farm-v3/failure.txt",e.ToString());Debug.LogException(e);}
                return;
            }
            if(!File.Exists(Request))return;
            File.Delete(Request);
            try { Build(); File.WriteAllText(Output+"/complete.txt","Build and route validation completed."); }
            catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());Debug.LogException(e);}
        }
        public static void BatchBuild()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Build();
        }
        [MenuItem("Dark Fantasy/Franks Farm/Build Architecture Revision")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play before rebuilding.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath)throw new InvalidOperationException("Open FranksFarm before requesting its revision. Other scenes are preserved.");
            if(SceneManager.sceneCount!=1)throw new InvalidOperationException("Close additive scenes before rebuilding the farm.");
            Directory.CreateDirectory(Output);Directory.CreateDirectory(Root+"/Meshes");Directory.CreateDirectory("Assets/Game/Scenes/Backups");
            // Save a uniquely named native copy before touching even a single scene object.
            string backup=AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksFarm_before_architecture.unity");
            EditorSceneManager.SaveScene(scene,backup,true);
            AssetDatabase.Refresh();
            foreach(var go in scene.GetRootGameObjects())UnityEngine.Object.DestroyImmediate(go);
            index=0;converted.Clear();roofs.Clear();upstairs.Clear();meshes.Clear();
            stone=Material("Weathered limestone","T_UnevenBrick_BaseColor.png",new Color(.68f,.71f,.67f));
            plaster=Material("Aged lime plaster","T_Plaster_BaseColor.png",new Color(.65f,.63f,.48f));
            wood=Material("Old oak","T_WoodTrim_BaseColor.png",new Color(.48f,.36f,.25f));
            roof=Material("Slate tiles","T_RoundTiles_BaseColor.png",new Color(.34f,.40f,.43f));
            iron=Material("Black iron",null,new Color(.07f,.085f,.09f));earth=Material("Forest floor","T_Noise_Terrain.png",new Color(.28f,.32f,.25f));
            trail=Material("Earth path","T_Noise_Terrain.png",new Color(.48f,.40f,.30f));linen=Material("Linen",null,new Color(.61f,.55f,.39f));
            red=Material("Faded red cloth",null,new Color(.27f,.065f,.045f));gold=Material("Brass",null,new Color(.55f,.31f,.07f));
            glass=Material("Unlit window",null,new Color(.018f,.03f,.035f));
            BuildHouse();BuildInterior();BuildGrounds();BuildForest();BuildPlayer();Lighting();
            PersistMeshes();
            Physics.SyncTransforms();ValidateRoutes();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            CaptureAll();
            if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(new Vector3(0,4,7),Quaternion.Euler(20,25,0),35);
            Debug.Log("[FranksFarmV2] COMPLETE: "+meshes.Count+" editable ProBuilder meshes, real apertures, furnished rooms, native route checks. Backup: "+backup);
        }
        static Material Material(string name,string texture,Color tint)
        {
            string p=Root+"/"+name.Replace(' ','_')+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(p);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,p);}
            m.SetColor("_BaseColor",tint);m.SetFloat("_Smoothness",.08f);
            if(texture!=null)m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot+texture));
            return m;
        }
        static void Group(string name,bool upper=false,bool top=false)
        {
            group=new GameObject(name).transform;if(upper)upstairs.Add(group.gameObject);if(top)roofs.Add(group.gameObject);
        }
        static GameObject Register(ProBuilderMesh pb,string name,Vector3 position,Material mat,bool collider,Vector3? box=null)
        {
            var go=pb.gameObject;go.name=name;go.transform.SetParent(group);go.transform.position=position;
            pb.ToMesh();pb.Refresh();pb.preserveMeshAssetOnDestroy=true;
            go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            foreach(var c in go.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(c);
            if(collider)
            {
                if(box.HasValue)go.AddComponent<BoxCollider>().size=box.Value;
                else go.AddComponent<MeshCollider>().sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;
            }
            // Metric projection gives each module consistent texture scale without stretching.
            var mesh=go.GetComponent<MeshFilter>().sharedMesh;var v=mesh.vertices;var n=mesh.normals;var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                var a=n[i];var q=v[i];
                uv[i]=Mathf.Abs(a.y)>.7f?new Vector2(q.x,q.z)*.5f:Mathf.Abs(a.x)>.7f?new Vector2(q.z,q.y)*.5f:new Vector2(q.x,q.y)*.5f;
            }
            mesh.uv=uv;meshes.Add(pb);return go;
        }
        static GameObject Box(string n,Vector3 p,Vector3 s,Material m,bool collision=true)
        {return Register(ShapeGenerator.GenerateCube(PivotLocation.Center,s),n,p,m,collision,s);}
        static GameObject Cylinder(string n,Vector3 p,float r,float h,Material m,int sides=8,bool collision=false)
        {return Register(ShapeGenerator.GenerateCylinder(PivotLocation.Center,sides,r,h,0),n,p,m,collision);}
        static GameObject Beam(string n,Vector3 a,Vector3 b,float width,Material m,bool collision=false)
        {
            var g=Box(n,(a+b)/2,new Vector3(width,(b-a).magnitude,width),m,collision);
            g.transform.rotation=Quaternion.FromToRotation(Vector3.up,b-a);return g;
        }
        static void PersistMeshes()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach(var pb in meshes)
                {
                    var mesh=pb.GetComponent<MeshFilter>().sharedMesh;
                    if(!AssetDatabase.Contains(mesh))AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Root+"/Meshes/PB_"+(index++).ToString("D4")+".asset"));
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
        }
        struct Aperture
        {
            public float c,w,b,t;public bool window;
            public Aperture(float center,float width,float bottom,float top,bool win=true){c=center;w=width;b=bottom;t=top;window=win;}
        }
        static void Wall(bool alongX,string name,float a,float b,float plane,float baseY,float height,Material mat,params Aperture[] holes)
        {
            Action<float,float,float,float> part=(start,end,lo,hi)=>
            {
                if(end-start<.01f||hi-lo<.01f)return;
                var p=alongX?new Vector3((start+end)/2,baseY+(lo+hi)/2,plane):new Vector3(plane,baseY+(lo+hi)/2,(start+end)/2);
                var s=alongX?new Vector3(end-start,hi-lo,.38f):new Vector3(.38f,hi-lo,end-start);
                Box(name,p,s,mat);
            };
            float cursor=a;
            foreach(var h in holes.OrderBy(x=>x.c))
            {
                part(cursor,h.c-h.w/2,0,height);part(h.c-h.w/2,h.c+h.w/2,0,h.b);part(h.c-h.w/2,h.c+h.w/2,h.t,height);
                cursor=h.c+h.w/2;
                if(h.window)Window(alongX,h.c,plane,baseY+h.b,h.w,h.t-h.b);
            }
            part(cursor,b,0,height);
        }
        static void Window(bool alongX,float c,float plane,float bottom,float width,float height)
        {
            Func<float,float,float,Vector3> point=(u,y,offset)=>alongX?new Vector3(u,y,plane+offset):new Vector3(plane+offset,y,u);
            foreach(float u in new[]{c-width/2,c+width/2})Box("Window jamb",point(u,bottom+height/2,0),alongX?new Vector3(.15f,height+.2f,.55f):new Vector3(.55f,height+.2f,.15f),wood);
            foreach(float y in new[]{bottom,bottom+height})Box("Stone window sill",point(c,y,0),alongX?new Vector3(width+.3f,.16f,.65f):new Vector3(.65f,.16f,width+.3f),stone);
            Box("Window mullion",point(c,bottom+height/2,0),alongX?new Vector3(.085f,height,.2f):new Vector3(.2f,height,.085f),iron);
            Box("Window transom",point(c,bottom+height*.6f,0),alongX?new Vector3(width,.075f,.2f):new Vector3(.2f,.075f,width),iron);
        }
        static void Gable(string n,float cx,float z,float width,float bottom,float rise)
        {
            var v=new[]{new Vector3(-width/2,0,-.16f),new Vector3(width/2,0,-.16f),new Vector3(0,rise,-.16f),new Vector3(-width/2,0,.16f),new Vector3(width/2,0,.16f),new Vector3(0,rise,.16f)};
            var faces=new[]{new Face(new[]{0,2,1}),new Face(new[]{3,4,5}),new Face(new[]{0,1,4,0,4,3}),new Face(new[]{1,2,5,1,5,4}),new Face(new[]{2,0,3,2,3,5})};
            Register(ProBuilderMesh.Create(v,faces),n,new Vector3(cx,bottom,z),plaster,false);
            Beam("Gable bargeboard",new Vector3(cx-width/2,bottom,z-.22f),new Vector3(cx,bottom+rise,z-.22f),.23f,wood);
            Beam("Gable bargeboard",new Vector3(cx,bottom+rise,z-.22f),new Vector3(cx+width/2,bottom,z-.22f),.23f,wood);
            Beam("Gable king post",new Vector3(cx,bottom,z-.23f),new Vector3(cx,bottom+rise,z-.23f),.22f,wood);
            for(int side=-1;side<=1;side+=2)
            {
                Beam("Gable quarter post",new Vector3(cx+side*width*.25f,bottom,z-.23f),new Vector3(cx+side*width*.25f,bottom+rise*.5f,z-.23f),.16f,wood);
                Beam("Gable diagonal brace",new Vector3(cx+side*width*.25f,bottom+.1f,z-.23f),new Vector3(cx,bottom+rise*.65f,z-.23f),.16f,wood);
            }
            Box("Gable tie",new Vector3(cx,bottom+.1f,z-.23f),new Vector3(width,.25f,.24f),wood,false);
        }
        static void Roof(string name,float cx,float z1,float z2,float width,float eaves,float rise)
        {
            float run=width/2+.65f;float angle=Mathf.Atan2(rise,run)*Mathf.Rad2Deg;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var g=Box(name+" tiles",new Vector3(cx+sign*run/2,eaves+rise/2,(z1+z2)/2),new Vector3(Mathf.Sqrt(run*run+rise*rise),.22f,z2-z1+1.3f),roof,false);
                g.transform.rotation=Quaternion.Euler(0,0,-sign*angle);
                Box("Eaves fascia",new Vector3(cx+sign*run,eaves,(z1+z2)/2),new Vector3(.2f,.28f,z2-z1+1.5f),wood,false);
            }
            Box("Ridge cap",new Vector3(cx,eaves+rise+.1f,(z1+z2)/2),new Vector3(.3f,.22f,z2-z1+1.6f),roof,false);
            Gable(name+" front gable",cx,z1,width,eaves,rise);Gable(name+" rear gable",cx,z2,width,eaves,rise);
        }
        static void DoorLeaf(Vector3 p,float width,float height,float yaw)
        {
            var pivot=new GameObject("Open oak door").transform;pivot.SetParent(group);pivot.position=p;pivot.rotation=Quaternion.Euler(0,yaw,0);
            var old=group;group=pivot;
            var leaf=Box("Oak plank door",Vector3.zero,new Vector3(width,height,.12f),wood);leaf.transform.localPosition=new Vector3(width/2,height/2,0);leaf.transform.localRotation=Quaternion.identity;
            foreach(float y in new[]{.5f,height-.5f}){var bar=Box("Iron hinge strap",Vector3.zero,new Vector3(width*.9f,.1f,.16f),iron,false);bar.transform.localPosition=new Vector3(width/2,y,0);bar.transform.localRotation=Quaternion.identity;}
            group=old;
        }
        static void BuildHouse()
        {
            Group("Architecture 01 | Ground floor stone shell");
            Box("Main foundation",new Vector3(0,-.18f,12),new Vector3(24,.36f,24),stone);
            Box("Kitchen wing foundation",new Vector3(-17,-.18f,13),new Vector3(10,.36f,18),stone);
            Box("Tools wing foundation",new Vector3(17,-.18f,12),new Vector3(10,.36f,24),stone);
            Wall(true,"Main front stone",-12,12,0,0,3.8f,stone,new Aperture(-8,1.5f,1.15f,2.7f),new Aperture(0,3,0,3.1f,false),new Aperture(8,1.5f,1.15f,2.7f));
            Wall(true,"Main rear stone",-12,12,24,0,3.8f,stone,new Aperture(-8,1.5f,1.15f,2.7f),new Aperture(0,2.6f,0,3,false),new Aperture(8,1.5f,1.15f,2.7f));
            Wall(false,"Main west",0,24,-12,0,3.8f,stone,new Aperture(12,2.4f,0,2.9f,false));
            Wall(false,"Main east",0,24,12,0,3.8f,stone,new Aperture(8,2.4f,0,2.9f,false),new Aperture(20,2,0,2.9f,false));
            Wall(false,"Kitchen exterior",4,22,-22,0,3.8f,stone,new Aperture(9,1.4f,1.15f,2.7f),new Aperture(17,1.4f,1.15f,2.7f));
            Wall(true,"Kitchen front",-22,-12,4,0,3.8f,stone,new Aperture(-17,1.6f,1.15f,2.7f));
            Wall(true,"Kitchen back",-22,-12,22,0,3.8f,stone,new Aperture(-17,1.4f,1.15f,2.7f));
            Wall(false,"Tools exterior",0,24,22,0,3.8f,stone,new Aperture(7,1.4f,1.2f,2.7f),new Aperture(19,1.4f,1.2f,2.7f));
            Wall(true,"Tools front",12,22,0,0,3.8f,stone,new Aperture(17,1.4f,1.2f,2.7f));
            Wall(true,"Tools rear",12,22,24,0,3.8f,stone,new Aperture(17,1.4f,1.2f,2.7f));
            // Interior doors form a loop, while the staircase and courtyard retain their own clear axes.
            for(int i=0;i<3;i++)Wall(false,"Hall west rooms",i*8,(i+1)*8,-3,0,3.6f,plaster,new Aperture(i*8+4,2.1f,0,2.8f,false));
            Wall(true,"Parlour dining",-12,-3,8,0,3.6f,plaster,new Aperture(-7,2.1f,0,2.8f,false));
            Wall(true,"Dining service room",-12,-3,16,0,3.6f,plaster,new Aperture(-7,2.1f,0,2.8f,false));
            Wall(false,"Hall stair room",0,16,3,0,3.6f,plaster,new Aperture(6,2.8f,0,3,false));
            Wall(false,"Hall rear room",16,24,3,0,3.6f,plaster,new Aperture(20,2.1f,0,2.8f,false));
            Wall(true,"Stair rear room",3,12,16,0,3.6f,plaster,new Aperture(9,2,0,2.8f,false));
            Wall(true,"Tools pantry",12,22,14,0,3.6f,plaster,new Aperture(17,2.1f,0,2.8f,false));
            // Main upper floor aperture follows the actual stair run exactly.
            Group("Architecture 02 | Upper floor",true);
            Box("Upper floor west",new Vector3(-3.85f,3.7f,12),new Vector3(16.3f,.2f,24),wood);
            Box("Upper floor east",new Vector3(9.85f,3.7f,12),new Vector3(4.3f,.2f,24),wood);
            Box("Upper floor stair front",new Vector3(6,3.7f,1),new Vector3(3.4f,.2f,2),wood);
            Box("Upper floor stair landing",new Vector3(6,3.7f,18.25f),new Vector3(3.4f,.2f,11.5f),wood);
            Wall(true,"Upper front plaster",-12,12,0,3.8f,3.6f,plaster,new Aperture(-8,1.5f,1.1f,2.6f),new Aperture(0,1.5f,1.1f,2.6f),new Aperture(8,1.5f,1.1f,2.6f));
            Wall(true,"Upper rear plaster",-12,12,24,3.8f,3.6f,plaster,new Aperture(-8,1.5f,1.1f,2.6f),new Aperture(8,1.5f,1.1f,2.6f));
            Wall(false,"Upper west plaster",0,24,-12,3.8f,3.6f,plaster,new Aperture(6,1.4f,1.1f,2.6f),new Aperture(18,1.4f,1.1f,2.6f));
            Wall(false,"Upper east plaster",0,24,12,3.8f,3.6f,plaster,new Aperture(6,1.4f,1.1f,2.6f),new Aperture(18,1.4f,1.1f,2.6f));
            Wall(true,"Nursery front gallery",-12,3,12,3.8f,3.4f,plaster,new Aperture(-8,2,0,2.7f,false));
            Wall(false,"Nursery side",0,12,-3,3.8f,3.4f,plaster);
            Wall(true,"Gallery dogleg screen",-5,12,15.5f,3.8f,3.4f,plaster);
            Wall(true,"Bedroom front",-12,12,20,3.8f,3.4f,plaster,new Aperture(-8,2,0,2.7f,false),new Aperture(8,2,0,2.7f,false));
            Wall(false,"Bedroom divide",20,24,1,3.8f,3.4f,plaster);
            Box("Frank closed bedroom door",new Vector3(8,5.2f,20),new Vector3(1.95f,2.8f,.15f),wood);
            Box("Frank dark window - wake target",new Vector3(8,5.65f,24),new Vector3(1.45f,1.45f,.04f),glass);
            // Timber frame marks storeys and subdivides the facade without plugging apertures.
            foreach(float z in new[]{-.25f,24.25f})
            {
                foreach(float x in new[]{-12f,-4,4,12})Box("Frame upright",new Vector3(x,5.6f,z),new Vector3(.24f,3.8f,.23f),wood,false);
                foreach(float y in new[]{3.85f,7.35f})Box("Storey tie beam",new Vector3(0,y,z),new Vector3(24.5f,.25f,.23f),wood,false);
                for(int side=-1;side<=1;side+=2)Beam("Diagonal oak brace",new Vector3(side*4,4.05f,z),new Vector3(side*6,5.6f,z),.18f,wood);
            }
            Group("Architecture 03 | Stairs and internal beams");
            for(int i=0;i<20;i++)Box("Oak stair tread "+i,new Vector3(6,(i+1)*.095f,2.5f+(i+.5f)*.5f),new Vector3(2.8f,(i+1)*.19f,.5f),wood);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float x=6+sign*1.55f;
                Beam("Stair handrail",new Vector3(x,1.1f,2.5f),new Vector3(x,4.9f,12.5f),.12f,wood);
                for(int i=0;i<=10;i++)Beam("Stair baluster",new Vector3(x,i*.38f,2.5f+i),new Vector3(x,1.1f+i*.38f,2.5f+i),.08f,wood);
            }
            for(int z=3;z<24;z+=5)Box("Hall ceiling beam",new Vector3(0,3.4f,z),new Vector3(6,.25f,.24f),wood,false);
            for(int z=6;z<22;z+=4)Box("Kitchen ceiling beam",new Vector3(-17,3.45f,z),new Vector3(10,.3f,.25f),wood,false);
            Group("Architecture 04 | Roofs and gables",false,true);
            Box("Main ceiling",new Vector3(0,7.3f,12),new Vector3(24,.2f,24),wood,false);
            Box("Kitchen ceiling",new Vector3(-17,3.7f,13),new Vector3(10,.2f,18),wood,false);
            Box("Tools ceiling",new Vector3(17,3.7f,12),new Vector3(10,.2f,24),wood,false);
            Roof("Main steep roof",0,0,24,24,7.5f,5);
            Roof("Kitchen lower roof",-17,4,22,10,3.9f,3.1f);
            Roof("Tools lower roof",17,0,24,10,3.9f,3.1f);
            Box("Kitchen stone chimney",new Vector3(-19,6.4f,17),new Vector3(1.4f,6.8f,1.5f),stone);
            Box("Chimney cap",new Vector3(-19,9.85f,17),new Vector3(1.8f,.22f,1.9f),stone,false);
            Box("Main chimney",new Vector3(7,10.4f,18),new Vector3(1.2f,5.2f,1.2f),stone);
            Group("Architecture 05 | Entrance porch and masonry details");
            Box("Porch stone floor",new Vector3(0,.02f,-2),new Vector3(8,.04f,4),stone);
            foreach(float x in new[]{-3.4f,3.4f})
            {
                Box("Porch stone plinth",new Vector3(x,.4f,-3.3f),new Vector3(.7f,.8f,.7f),stone);
                Box("Porch oak column",new Vector3(x,2.15f,-3.3f),new Vector3(.3f,3.5f,.3f),wood);
                Beam("Porch curved brace proxy",new Vector3(x,2.9f,-3.3f),new Vector3(x-Mathf.Sign(x)*1.3f,3.9f,-3.3f),.2f,wood);
            }
            Roof("Porch gable",0,-4,0,8,3.9f,2.1f);
            DoorLeaf(new Vector3(-1.45f,0,.2f),1.4f,3,85);DoorLeaf(new Vector3(1.45f,0,.2f),1.4f,3,95);
            foreach(var corner in new[]{new Vector3(-12,0,0),new Vector3(12,0,0),new Vector3(-22,0,4),new Vector3(22,0,0)})
                for(int row=0;row<7;row++)Box("Dressed corner quoin",corner+new Vector3(0,.26f+row*.5f,-.04f),new Vector3(row%2==0?.7f:.5f,.44f,.6f),stone,false);
            Lantern(new Vector3(-2.4f,2.5f,-.6f),true);Lantern(new Vector3(2.4f,2.5f,-.6f),true);
        }
        static Material Convert(Material source)
        {
            if(source==null)return wood;
            if(converted.TryGetValue(source,out var result))return result;
            result=new Material(Shader.Find("Universal Render Pipeline/Lit"));result.name="Farm "+source.name;
            string textureProperty=source.GetTexturePropertyNames().FirstOrDefault(p=>(p=="_BaseMap"||p=="_MainTex"||p=="_BaseColorMap")&&source.GetTexture(p)!=null);
            Texture tex=textureProperty!=null?source.GetTexture(textureProperty):null;
            if(textureProperty!=null){result.SetTextureScale("_BaseMap",source.GetTextureScale(textureProperty));result.SetTextureOffset("_BaseMap",source.GetTextureOffset(textureProperty));}
            if(source.name.IndexOf("Leaves_Pine",StringComparison.OrdinalIgnoreCase)>=0)
                tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AssetReview/q_stylized-nature-megakit/Textures_q_stylized-nature-megakit/Leaf_Pine.png");
            result.SetTexture("_BaseMap",tex);result.SetColor("_BaseColor",new Color(.7f,.65f,.55f));result.SetFloat("_Smoothness",.06f);
            if(source.name.IndexOf("Leaves",StringComparison.OrdinalIgnoreCase)>=0){result.SetFloat("_Cull",0);result.SetFloat("_AlphaClip",1);result.EnableKeyword("_ALPHATEST_ON");result.SetFloat("_Cutoff",.45f);}
            if(source.name.IndexOf("Leaves_Pine",StringComparison.OrdinalIgnoreCase)>=0)result.SetColor("_BaseColor",new Color(.18f,.27f,.12f));
            AssetDatabase.CreateAsset(result,AssetDatabase.GenerateUniqueAssetPath(Root+"/Prop_"+source.name.Replace('/','_')+".mat"));converted[source]=result;return result;
        }
        static GameObject Prop(string file,Vector3 bottom,float targetHeight,float yaw=0,bool collision=false,bool nature=false)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>((nature?Nature:Props)+file+".fbx");
            if(source==null){Debug.LogWarning("[FranksFarmV2] Missing optional prop "+file);return null;}
            var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.name=file;go.transform.SetParent(group);go.transform.rotation=Quaternion.Euler(0,yaw,0)*go.transform.rotation;
            var renderers=go.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return go;
            var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
            if(b.size.y>.001f)go.transform.localScale*=targetHeight/b.size.y;
            b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
            go.transform.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var r in renderers)r.sharedMaterials=r.sharedMaterials.Select(Convert).ToArray();
            foreach(var col in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(col);
            if(collision)
            {
                b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                var holder=new GameObject(file+" collider");holder.transform.SetParent(group);holder.transform.position=b.center;
                holder.AddComponent<BoxCollider>().size=new Vector3(b.size.x*.85f,b.size.y,b.size.z*.85f);
            }
            return go;
        }
        static void Lantern(Vector3 p,bool shadows=false)
        {
            Prop("Lantern_Wall",p-Vector3.up*.3f,.65f,180);
            var g=new GameObject("Warm lantern light");g.transform.SetParent(group);g.transform.position=p;
            var l=g.AddComponent<Light>();l.type=LightType.Point;l.range=8;l.intensity=5;l.color=new Color(1,.64f,.29f);l.shadows=shadows?LightShadows.Soft:LightShadows.None;
        }
        static void Shelving(Vector3 p,float w,float h,float yaw)
        {
            var old=group;group=new GameObject("Hand-built oak shelving").transform;group.SetParent(old);group.position=p;group.rotation=Quaternion.Euler(0,yaw,0);
            Action<string,Vector3,Vector3> cube=(n,pos,size)=>{var g=Box(n,Vector3.zero,size,wood);g.transform.localPosition=pos;g.transform.localRotation=Quaternion.identity;};
            foreach(float x in new[]{-w/2,w/2})foreach(float z in new[]{-.35f,.35f})cube("Shelf upright",new Vector3(x,h/2,z),new Vector3(.09f,h,.09f));
            for(float y=.25f;y<h;y+=.65f)cube("Shelf board",new Vector3(0,y,0),new Vector3(w+.1f,.08f,.85f));
            group=old;
        }
        static void PlankFloor(float x1,float x2,float z1,float z2,float y)
        {
            var vertices=new List<Vector3>();var faces=new List<Face>();int row=0;
            for(float x=x1;x<x2;x+=.32f,row++)for(float z=z1-(row%2)*1.2f;z<z2;z+=2.4f)
            {
                float a=Mathf.Max(z,z1),b=Mathf.Min(z+2.4f,z2);if(b-a<.02f)continue;int k=vertices.Count;
                vertices.AddRange(new[]{new Vector3(x+.008f,y,a+.008f),new Vector3(Mathf.Min(x+.312f,x2),y,a+.008f),new Vector3(Mathf.Min(x+.312f,x2),y,b-.008f),new Vector3(x+.008f,y,b-.008f)});
                var f=new Face(new[]{k,k+3,k+2,k,k+2,k+1});f.submeshIndex=(row+(int)(z*2)+1000)%3;faces.Add(f);
            }
            var mats=new[]{Material("Floor oak A",null,new Color(.24f,.145f,.075f)),Material("Floor oak B",null,new Color(.20f,.115f,.06f)),Material("Floor oak C",null,new Color(.27f,.17f,.09f))};
            var pb=ProBuilderMesh.Create(vertices,faces);var go=Register(pb,"Individual oak floorboards",Vector3.zero,mats[0],false);go.GetComponent<MeshRenderer>().sharedMaterials=mats;
        }
        static void Table(Vector3 p,float height=1)
        {Prop("Table_Large",p,height,0,true);}
        static void Candle(Vector3 p)
        {
            Prop("CandleStick",p,.45f);
            var l=new GameObject("Candle pool").AddComponent<Light>();l.transform.SetParent(group);l.transform.position=p+Vector3.up*.5f;l.type=LightType.Point;l.range=4;l.intensity=2;l.color=new Color(1,.57f,.22f);
        }
        static void Rug(Vector3 p,Vector3 size)
        {
            Box("Faded woven rug",p+Vector3.up*.015f,new Vector3(size.x,.03f,size.z),red,false);
            foreach(float x in new[]{-size.x/2+.12f,size.x/2-.12f})Box("Rug woven border",p+new Vector3(x,.035f,0),new Vector3(.12f,.012f,size.z-.2f),linen,false);
        }
        static void BuildInterior()
        {
            Group("Interior 01 | Hall parlour and dining");
            PlankFloor(-11.8f,11.8f,.2f,23.8f,.018f);
            Rug(new Vector3(0,0,10),new Vector3(2.3f,0,15));
            Prop("Bench",new Vector3(-2.25f,0,3),.9f,90,true);
            Prop("Shelf_Arch",new Vector3(-10.8f,0,3),2.5f,90,true);
            var broken=Prop("Table_Large",new Vector3(-7,0,4),.7f);if(broken!=null)broken.transform.rotation=Quaternion.Euler(0,18,17);
            Box("Letter with dried tear stains - story marker",new Vector3(-6.7f,1.02f,4),new Vector3(.34f,.015f,.48f),linen,false);
            Prop("Chair_1",new Vector3(-5.5f,0,5.5f),1.1f,140,true);
            Table(new Vector3(-7,0,12));Rug(new Vector3(-7,0,12),new Vector3(5,0,5.5f));
            for(int side=-1;side<=1;side+=2)for(int i=0;i<2;i++)Prop("Chair_1",new Vector3(-7+side*1.65f,0,11+i*2),1.05f,side<0?90:-90,true);
            Candle(new Vector3(-7,1.02f,12));
            for(int i=0;i<3;i++){Prop("Table_Plate",new Vector3(-7.3f,1.03f,11+i),.05f);Prop("Table_Knife",new Vector3(-6.7f,1.03f,11+i),.025f);}
            Lantern(new Vector3(-1.9f,2.6f,10),true);Lantern(new Vector3(-9.8f,2.7f,14));Lantern(new Vector3(1.8f,2.6f,22),true);
            Group("Interior 02 | Working kitchen");
            // A substantial hearth, not a decorative flat black rectangle.
            Box("Hearth stone base",new Vector3(-20.5f,.2f,18),new Vector3(2.5f,.4f,3.4f),stone);
            Box("Hearth left jamb",new Vector3(-21.4f,1.25f,18),new Vector3(.45f,2.1f,3.2f),stone);
            Box("Hearth right jamb",new Vector3(-19.6f,1.25f,18),new Vector3(.45f,2.1f,3.2f),stone);
            Box("Hearth lintel",new Vector3(-20.5f,2.45f,18),new Vector3(2.7f,.4f,3.4f),stone);
            Box("Hearth chimney hood",new Vector3(-20.5f,3,18),new Vector3(2,1,2.7f),stone);
            for(int i=0;i<3;i++)Cylinder("Firewood",new Vector3(-20.5f,.5f,17.3f+i*.5f),.12f,1.2f,wood).transform.rotation=Quaternion.Euler(0,0,90);
            var fire=new GameObject("Hearth ember light").AddComponent<Light>();fire.transform.SetParent(group);fire.transform.position=new Vector3(-20.3f,.9f,18);fire.type=LightType.Point;fire.range=6;fire.intensity=5;fire.color=new Color(1,.35f,.08f);
            Table(new Vector3(-17,0,11),1.05f);
            Prop("Workbench_Drawers",new Vector3(-20,0,6),1.1f,0,true);
            Shelving(new Vector3(-13,0,18),3,2.6f,-90);
            for(int i=0;i<4;i++)Prop("Pot_1",new Vector3(-13,1+i%2*.6f,16.8f+i*.65f),.32f);
            Prop("Barrel",new Vector3(-20.3f,0,13.5f),1.1f,0,true);
            Prop("Table_Knife",new Vector3(-16.5f,1.1f,11),.04f,30);
            Box("Chopping board",new Vector3(-17.2f,1.08f,11),new Vector3(.8f,.06f,.65f),wood,false);
            for(int i=0;i<4;i++)
            {
                Beam("Hanging butcher hook",new Vector3(-14+i*.55f,3.4f,7),new Vector3(-14+i*.55f,2.7f,7),.04f,iron);
                Cylinder("Animal joint silhouette",new Vector3(-14+i*.55f,2.2f,7),.18f,.9f,red,6);
                Cylinder("Exposed animal bone",new Vector3(-14+i*.55f,1.65f,7),.06f,.3f,linen,6);
            }
            Lantern(new Vector3(-16,2.7f,8),true);
            Group("Interior 03 | Frank's tools and pantry");
            Prop("Shelf_Arch",new Vector3(20.8f,0,7),2.8f,-90,true);
            Shelving(new Vector3(15,0,1),3,2.4f,180);
            Table(new Vector3(17,0,10),1.1f);
            for(int i=0;i<5;i++)
            {
                Beam("Specialist weapon shaft",new Vector3(20.6f,.5f,4+i*1.2f),new Vector3(20.6f,2.2f,4+i*1.2f),.07f,wood);
                Box("Specialist iron tool head",new Vector3(20.6f,2.2f,4+i*1.2f),new Vector3(.12f,.35f,.6f),iron,false);
            }
            Cylinder("Bone-breaking artifact core",new Vector3(17,1.4f,10),.2f,.5f,gold,6);
            Box("Bone crusher jaws",new Vector3(18.5f,1.3f,10),new Vector3(.7f,.4f,.7f),iron,false);
            for(int i=0;i<3;i++)Prop("Barrel",new Vector3(18.5f+i*1.2f,0,20),1.1f,0,true);
            Lantern(new Vector3(18.5f,2.8f,11),true);Lantern(new Vector3(9.5f,2.8f,5));
            Group("Interior 04 | Upstairs nursery and gallery",true);
            PlankFloor(-11.8f,4.3f,.2f,23.8f,3.818f);PlankFloor(7.7f,11.8f,.2f,23.8f,3.818f);PlankFloor(4.3f,7.7f,12.5f,23.8f,3.818f);
            Rug(new Vector3(-8,3.8f,6),new Vector3(4,0,5));
            Prop("Bed_Twin1",new Vector3(-9,3.8f,3),1.05f,0,true);
            Shelving(new Vector3(-5,3.8f,3),1,1.1f,0);
            for(int i=0;i<3;i++)
            {
                Cylinder("Doll body",new Vector3(-9+i*.7f,4.08f,7),.11f,.36f,i==0?red:linen,6);
                var head=GameObject.CreatePrimitive(PrimitiveType.Sphere);head.name="Doll head";head.transform.SetParent(group);head.transform.position=new Vector3(-9+i*.7f,4.4f,7);head.transform.localScale=Vector3.one*.23f;head.GetComponent<Renderer>().sharedMaterial=linen;UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            }
            Prop("Chair_1",new Vector3(-5,3.8f,9),1,190,true);
            Rug(new Vector3(-.5f,3.8f,18),new Vector3(16,0,1.35f));
            Shelving(new Vector3(-10.8f,3.8f,18.5f),1,.95f,90);
            Candle(new Vector3(-10.8f,4.75f,18.5f));Lantern(new Vector3(0,6.3f,18.8f));
            Box("Key backing board",new Vector3(9.7f,5.45f,19.75f),new Vector3(.45f,.6f,.12f),wood,false);
            Cylinder("Key head",new Vector3(9.7f,5.45f,19.6f),.09f,.045f,gold,12).transform.rotation=Quaternion.Euler(90,0,0);
            Box("Key stem",new Vector3(9.7f,5.25f,19.6f),new Vector3(.045f,.3f,.045f),gold,false);
            Box("Key teeth",new Vector3(9.76f,5.13f,19.6f),new Vector3(.15f,.055f,.045f),gold,false);
            Prop("Bed_Twin2",new Vector3(6,3.8f,22),1.5f,90,true);
            // Small beams repeat along the gallery to establish depth from eye height.
            for(int x=-10;x<12;x+=4)Box("Gallery transverse beam",new Vector3(x,7,18),new Vector3(.18f,.22f,4),wood,false);
        }
        static void Fence(float x1,float x2,float z)
        {
            for(float x=x1;x<=x2;x+=2)Box("Fence post",new Vector3(x,.75f,z),new Vector3(.17f,1.5f,.17f),wood);
            foreach(float y in new[]{.55f,1.05f})Box("Fence rail",new Vector3((x1+x2)/2,y,z),new Vector3(x2-x1,.12f,.1f),wood);
        }
        static void Shed(float x,float z,float w,float depth)
        {
            foreach(float sx in new[]{-w/2,w/2})foreach(float sz in new[]{-depth/2,depth/2})Box("Shed post",new Vector3(x+sx,1.6f,z+sz),new Vector3(.22f,3.2f,.22f),wood);
            var r=Box("Shed lean-to roof",new Vector3(x,3.3f,z),new Vector3(w+1,.18f,depth+1),roof,false);r.transform.rotation=Quaternion.Euler(12,0,0);
            Box("Shed rear boarding",new Vector3(x,1.5f,z+depth/2),new Vector3(w,3,.15f),wood);
        }
        static void BuildGrounds()
        {
            Group("Grounds 01 | Enclosed working yard");
            Box("Yard earth",new Vector3(0,-.06f,42.5f),new Vector3(44,.12f,37),trail);
            foreach(int side in new[]{-1,1})
            {
                Box("High perimeter wall",new Vector3(side*22,2.75f,42.5f),new Vector3(.8f,5.5f,37),stone);
                Box("Wall coping",new Vector3(side*22,5.55f,42.5f),new Vector3(1,.2f,37),stone,false);
                for(int z=26;z<=60;z+=6)Box("Wall buttress",new Vector3(side*21.55f,2.4f,z),new Vector3(.8f,4.8f,1),stone);
            }
            Box("West wall return",new Vector3(-22,2.75f,23),new Vector3(.8f,5.5f,2),stone);
            Box("Back perimeter wall",new Vector3(0,2.75f,61),new Vector3(44,5.5f,.8f),stone);
            Box("Back coping",new Vector3(0,5.55f,61),new Vector3(44,.2f,1),stone,false);
            Fence(-21,-1.5f,48);Fence(1.5f,21,48);Fence(-21,-10,35);Fence(10,21,39);
            Shed(-16,30,8,7);Shed(16,33,8,9);
            // Segmented well masonry leaves an actual dark opening.
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI*2/12;var p=new Vector3(-6+Mathf.Cos(a)*1.1f,.6f,39+Mathf.Sin(a)*1.1f);
                var b=Box("Well stone",p,new Vector3(.6f,1.2f,.45f),stone);b.transform.rotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,0);
            }
            foreach(float x in new[]{-7.3f,-4.7f})Box("Well timber upright",new Vector3(x,1.8f,39),new Vector3(.2f,3.6f,.2f),wood);
            Box("Well crossbeam",new Vector3(-6,3.5f,39),new Vector3(3,.22f,.22f),wood);
            Prop("Barrel",new Vector3(-11,0,31),1.1f,0,true);
            var random=new System.Random(72);
            for(int i=0;i<50;i++)
            {
                float x=-18+(i%10)*3.8f+(float)random.NextDouble()*.5f,z=50+(i/10)*2+(float)random.NextDouble()*.6f;
                var parent=new GameObject("Sheep placeholder "+(i+1)).transform;parent.SetParent(group);parent.position=new Vector3(x,0,z);parent.rotation=Quaternion.Euler(0,random.Next(360),0);
                var body=GameObject.CreatePrimitive(PrimitiveType.Capsule);body.name="Wool body";body.transform.SetParent(parent);body.transform.localPosition=new Vector3(0,.8f,0);body.transform.localRotation=Quaternion.Euler(90,0,0);body.transform.localScale=new Vector3(.65f,.65f,.65f);body.GetComponent<Renderer>().sharedMaterial=linen;UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
                var head=GameObject.CreatePrimitive(PrimitiveType.Cube);head.name="Head";head.transform.SetParent(parent);head.transform.localPosition=new Vector3(0,.95f,.7f);head.transform.localScale=new Vector3(.26f,.35f,.4f);head.GetComponent<Renderer>().sharedMaterial=iron;UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
                var cc=parent.gameObject.AddComponent<BoxCollider>();cc.center=new Vector3(0,.55f,.1f);cc.size=new Vector3(.6f,1.1f,1.1f);
                for(int j=0;j<4;j++){var leg=GameObject.CreatePrimitive(PrimitiveType.Cube);leg.name="Leg";leg.transform.SetParent(parent);leg.transform.localPosition=new Vector3(j%2==0?-.22f:.22f,.25f,j<2?-.35f:.35f);leg.transform.localScale=new Vector3(.1f,.5f,.1f);leg.GetComponent<Renderer>().sharedMaterial=iron;UnityEngine.Object.DestroyImmediate(leg.GetComponent<Collider>());}
            }
            Lantern(new Vector3(-2,2.6f,25),true);Lantern(new Vector3(-15,2.5f,33));Lantern(new Vector3(16,2.5f,38));
        }
        static Vector3[] Route={new Vector3(0,0,-86),new Vector3(8,0,-72),new Vector3(9,0,-60),new Vector3(-6,0,-48),new Vector3(-11,0,-35),new Vector3(-6,0,-23),new Vector3(0,0,-12),new Vector3(0,0,-4)};
        static float DistanceToPath(Vector3 p)
        {
            float min=999;
            for(int i=0;i<Route.Length-1;i++){var v=Route[i+1]-Route[i];float t=Mathf.Clamp01(Vector3.Dot(p-Route[i],v)/v.sqrMagnitude);min=Mathf.Min(min,Vector3.Distance(p,Route[i]+v*t));}return min;
        }
        static void BuildForest()
        {
            Group("Grounds 02 | Forest arrival and winding path");
            Box("Landscape base",new Vector3(0,-.5f,-25),new Vector3(150,1,200),earth);
            var verts=new List<Vector3>();var faces=new List<Face>();
            // Continuous ribbon removes the gaps and rectangular overlaps of the first draft.
            for(int i=0;i<Route.Length;i++)
            {
                var tangent=(Route[Mathf.Min(i+1,Route.Length-1)]-Route[Mathf.Max(0,i-1)]).normalized;
                var side=Vector3.Cross(Vector3.up,tangent)*2.2f;
                verts.Add(Route[i]-side+Vector3.up*.025f);verts.Add(Route[i]+side+Vector3.up*.025f);
                if(i>0){int k=i*2;faces.Add(new Face(new[]{k-2,k,k+1,k-2,k+1,k-1}));}
            }
            Register(ProBuilderMesh.Create(verts,faces),"Continuous winding earth path",Vector3.zero,trail,false);
            Cylinder("Portal clearing",new Vector3(0,.02f,-86),6.5f,.04f,trail,18);
            for(int side=-1;side<=1;side+=2)
            {
                Box("Portal standing stone",new Vector3(side*1.8f,2.3f,-90),new Vector3(.8f,4.6f,.9f),stone);
                for(int i=0;i<3;i++)Box("Portal weathered marking",new Vector3(side*1.8f,1+i*.8f,-89.52f),new Vector3(.3f,.06f,.02f),gold,false);
            }
            Box("Portal lintel",new Vector3(0,4.7f,-90),new Vector3(4.5f,.65f,1),stone);
            var random=new System.Random(251);
            for(int i=0;i<155;i++)
            {
                var p=new Vector3((float)random.NextDouble()*100-50,0,-8-(float)random.NextDouble()*92);
                if(DistanceToPath(p)<5.5f||Vector3.Distance(p,Route[0])<9)continue;
                string file=i%4==0?"DeadTree_"+(1+i%5):"Pine_"+(1+i%4);
                Prop(file,p,8+(float)random.NextDouble()*5,random.Next(360),false,true);
                Cylinder("Tree trunk collision",p+Vector3.up*2,.3f,4,wood,6,true).GetComponent<MeshRenderer>().enabled=false;
            }
            for(int i=0;i<38;i++)
            {
                var p=new Vector3((float)random.NextDouble()*75-37,0,-10-(float)random.NextDouble()*86);
                if(DistanceToPath(p)<3.5f||Vector3.Distance(p,Route[0])<8)continue;
                Prop("Rock_Medium_3",p,.5f+(float)random.NextDouble()*1.4f,random.Next(360),true,true);
            }
            for(int i=0;i<90;i++)
            {
                int seg=random.Next(Route.Length-1);float t=(float)random.NextDouble();
                var p=Vector3.Lerp(Route[seg],Route[seg+1],t);
                var tangent=(Route[seg+1]-Route[seg]).normalized;
                p+=Vector3.Cross(Vector3.up,tangent)*(i%2==0?1:-1)*(3.1f+(float)random.NextDouble()*1.2f);
                if(Vector3.Distance(p,Route[0])<8)continue;
                Prop(i%3==0?"Fern_1":"Grass_Common_Tall",p,.35f+(float)random.NextDouble()*.35f,random.Next(360),false,true);
            }
            foreach(int i in new[]{1,3,5})
            {
                var p=Route[i]+new Vector3(2.8f,0,0);
                Box("Path lantern post",p+Vector3.up*1.2f,new Vector3(.15f,2.4f,.15f),wood);
                Lantern(p+Vector3.up*2.4f);
            }
            Prop("Barrel",new Vector3(4,0,-85),1,0,true);
        }
        static void BuildPlayer()
        {
            Group("Walkthrough | Player and review markers");
            var p=new GameObject("Farm walkthrough player");p.transform.SetParent(group);p.transform.position=new Vector3(0,.05f,-83);
            var cc=p.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.3f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.25f;
            var cg=new GameObject("Main Camera");cg.tag="MainCamera";cg.transform.SetParent(p.transform);cg.transform.localPosition=new Vector3(0,1.65f,0);
            var cam=cg.AddComponent<Camera>();cam.nearClipPlane=.05f;cam.farClipPlane=240;cam.fieldOfView=72;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.075f,.105f,.14f);cg.AddComponent<AudioListener>();
            var fpc=p.AddComponent<FirstPersonController>();var so=new SerializedObject(fpc);so.FindProperty("cameraPivot").objectReferenceValue=cg.transform;so.FindProperty("showDebugOverlay").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void Lighting()
        {
            Group("Lighting | Cool exterior and warm inhabited rooms");
            var moon=new GameObject("Moonlight").AddComponent<Light>();moon.transform.SetParent(group);moon.type=LightType.Directional;moon.intensity=1.2f;moon.color=new Color(.62f,.72f,.9f);moon.shadows=LightShadows.Soft;moon.transform.rotation=Quaternion.Euler(43,-28,0);
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.38f,.46f,.57f);RenderSettings.ambientEquatorColor=new Color(.24f,.28f,.34f);RenderSettings.ambientGroundColor=new Color(.12f,.14f,.15f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=new Color(.075f,.105f,.14f);RenderSettings.fogStartDistance=40;RenderSettings.fogEndDistance=145;
            RenderSettings.skybox=null;
        }
        public static void ValidateRoutes()
        {
            Physics.SyncTransforms();
            var points=new[]{new Vector3(0,0,-83),new Vector3(0,0,1),new Vector3(0,0,23),new Vector3(0,0,29),new Vector3(-7,0,12),new Vector3(-17,0,11),new Vector3(6,3.8f,13.5f),new Vector3(-8,3.8f,18),new Vector3(8,3.8f,18)};
            foreach(var p in points)if(!Physics.Raycast(p+Vector3.up*.15f,Vector3.down,.5f))throw new InvalidOperationException("No floor at "+p);
            var probe=new GameObject("Temporary traversal capsule");
            try
            {
                probe.transform.position=new Vector3(6,.05f,1.5f);var cc=probe.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.3f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.25f;
                Physics.SyncTransforms();for(int i=0;i<160;i++)cc.Move(new Vector3(0,-.08f,.075f));
                if(probe.transform.position.z<13||probe.transform.position.y<3.6f)throw new InvalidOperationException("Stair ascent blocked "+probe.transform.position);
                MoveTo(cc,new Vector3(-8,3.8f,13.5f));MoveTo(cc,new Vector3(-8,3.8f,18));MoveTo(cc,new Vector3(8,3.8f,18));
                MoveTo(cc,new Vector3(-8,3.8f,18));MoveTo(cc,new Vector3(-8,3.8f,13.5f));MoveTo(cc,new Vector3(6,3.8f,13.5f));
                for(int i=0;i<160;i++)cc.Move(new Vector3(0,-.08f,-.075f));
                if(probe.transform.position.z>2||probe.transform.position.y>.2f)throw new InvalidOperationException("Stair descent blocked "+probe.transform.position);
            }
            finally{UnityEngine.Object.DestroyImmediate(probe);}
            Debug.Log("[FranksFarmV2] PASS: floor landmarks; physical capsule staircase and full upstairs key route in both directions.");
        }
        static void MoveTo(CharacterController cc,Vector3 target)
        {
            for(int i=0;i<600;i++)
            {
                var d=target-cc.transform.position;d.y=0;if(d.magnitude<.12f)return;cc.Move(d.normalized*.075f+Vector3.down*.08f);
            }
            throw new InvalidOperationException("Blocked route segment toward "+target+" at "+cc.transform.position);
        }
        public static void OpenForReview()
        {
            EditorSceneManager.OpenScene(ScenePath);
            if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(new Vector3(0,4,7),Quaternion.Euler(15,20,0),38);
        }
        public static void VerifySaved()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);roofs.Clear();upstairs.Clear();
            foreach(var g in scene.GetRootGameObjects())
            {
                if(g.name.Contains("Roofs"))roofs.Add(g);
                if(g.name.Contains("Upper floor")||g.name.Contains("Upstairs"))upstairs.Add(g);
            }
            ValidateRoutes();CaptureAll();Debug.Log("[FranksFarmV2] Saved scene reopened and verified.");
        }
        public static void CaptureAll()
        {
            Directory.CreateDirectory(Output);
            var go=new GameObject("Temporary review camera");var c=go.AddComponent<Camera>();c.nearClipPlane=.05f;c.farClipPlane=300;c.fieldOfView=65;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.075f,.105f,.14f);
            try
            {
                Shot(c,"01-approach",new Vector3(-8,1.8f,-25),new Vector3(0,4,0));
                Shot(c,"02-porch",new Vector3(-4.8f,1.75f,-8),new Vector3(0,2,-.2f));
                Shot(c,"03-hall",new Vector3(0,1.7f,2),new Vector3(0,1.7f,16));
                Shot(c,"04-kitchen",new Vector3(-13.5f,1.7f,9),new Vector3(-19,1.4f,17));
                Shot(c,"05-nursery",new Vector3(-7,5.5f,11),new Vector3(-8,4.7f,4));
                Shot(c,"06-gallery-key",new Vector3(-5,5.5f,18),new Vector3(9.5f,5.3f,19));
                Shot(c,"07-courtyard",new Vector3(0,1.8f,47),new Vector3(0,5,24));
                bool fog=RenderSettings.fog;RenderSettings.fog=false;
                Shot(c,"08-overview",new Vector3(-55,70,-57),new Vector3(0,0,-5),true,70);
                foreach(var g in roofs)g.SetActive(false);foreach(var g in upstairs)g.SetActive(false);
                Shot(c,"09-ground-plan",new Vector3(0,65,12),new Vector3(0,0,12),true,24);
                foreach(var g in upstairs)g.SetActive(true);
                Shot(c,"10-upper-plan",new Vector3(0,65,12),new Vector3(0,3.8f,12),true,24);
                foreach(var g in roofs)g.SetActive(true);RenderSettings.fog=fog;
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        static void Shot(Camera c,string name,Vector3 p,Vector3 target,bool ortho=false,float size=0)
        {
            c.transform.position=p;c.transform.LookAt(target,ortho&&Mathf.Abs(p.x-target.x)<.01f?Vector3.forward:Vector3.up);c.orthographic=ortho;c.orthographicSize=size;
            var rt=new RenderTexture(1600,1000,24);var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);var old=RenderTexture.active;
            try{c.targetTexture=rt;
                // First render initializes URP camera resources; capture a fully initialized frame.
                c.Render();c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+name+".png",tex.EncodeToPNG());}
            finally{c.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
