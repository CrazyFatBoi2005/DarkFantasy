using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Castle;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class CastleHubAuthoring
    {
        public const string ScenePath = "Assets/Game/Scenes/Game/CastleHub.unity";
        public const string Root = "Assets/Game/Art/CastleHub";
        public const string PrefabPath = Root + "/CastleHubEnvironment.prefab";
        const string Output = "output/castle-hub-unity";
        const string SharedArt = "Assets/Game/Art/FranksFarmArchitecture/";
        static readonly Dictionary<string, List<MeshFilter>> batches = new();
        static Transform environment;
        static Mesh cube;
        static Material stone, floor, iron, oak, cloth, brass, bone;
        static int geometryId;

        [MenuItem("Dark Fantasy/Castle Hub/Build Approved Hub")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before building.");
            RequireSavedScenes("rebuilding the hub");
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Root + "/Meshes"); Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();
            if (File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Output + "/rollback");
                File.Copy(ScenePath, Output + "/rollback/CastleHub.before.unity", true);
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            environment = new GameObject("Castle Hub | approved environment").transform;
            batches.Clear(); geometryId = 0;
            stone = LoadMaterial(SharedArt + "Weathered_limestone.mat");
            floor = LoadMaterial(SharedArt + "Damp_foundation_stone.mat");
            iron = LoadMaterial(SharedArt + "Black_iron.mat");
            oak = LoadMaterial(SharedArt + "Floor_oak_C.mat");
            cloth = LoadMaterial(SharedArt + "Faded_red_cloth.mat");
            brass = LoadMaterial(SharedArt + "Brass.mat");
            bone = MakeMaterial("Candle wax", new Color(.55f,.5f,.35f));
            cube = SharedCube();
            MainHall(); Portal(); Window(); Gates(); LowerRooms(); Furniture(); Carpet();
            CombineArchitecture();
            AssetDatabase.SaveAssets();
            var renderers=environment.GetComponentsInChildren<MeshRenderer>(true);
            File.WriteAllLines(Output+"/assembly-stats.txt",new[]{"meshRenderers="+renderers.Length,"lights="+environment.GetComponentsInChildren<Light>(true).Length,"rigidbodies="+environment.GetComponentsInChildren<Rigidbody>(true).Length,"triangles="+renderers.Sum(r=>CountTriangles(r.GetComponent<MeshFilter>().sharedMesh))});
            var saved = PrefabUtility.SaveAsPrefabAssetAndConnect(environment.gameObject, PrefabPath, InteractionMode.AutomatedAction);
            if (!saved) throw new IOException("Environment prefab save failed.");
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.name = "Player | shared offline review";
            player.transform.SetPositionAndRotation(new Vector3(0,.2f,-8), Quaternion.identity);
            if (!player.GetComponent<ConveyorPlayerInteraction>()) player.AddComponent<ConveyorPlayerInteraction>();
            var lanternSource=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab");
            var carried=(GameObject)PrefabUtility.InstantiatePrefab(lanternSource,player.transform);carried.name="Shared starting ring lantern";
            var hands=player.GetComponent<DarkFantasy.Items.ItemHands>();var handsData=new SerializedObject(hands);
            handsData.FindProperty("startingItem").objectReferenceValue=carried.GetComponent<DarkFantasy.Items.HeldItem>();handsData.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(hands);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.025f,.03f,.045f);
            var ambient = new SphericalHarmonicsL2(); ambient.AddAmbientLight(RenderSettings.ambientLight); RenderSettings.ambientProbe = ambient;
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(.027f,.034f,.048f);
            RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .017f;
            RenderSettings.skybox = null;
            foreach (var camera in player.GetComponentsInChildren<Camera>(true))
            { camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=RenderSettings.fogColor;PrefabUtility.RecordPrefabInstancePropertyModifications(camera); }
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/status.txt", "built");
            Debug.Log("[DarkFantasy] Castle hub built: one shared portal, opposite gates, one rug, lower lantern heap/iron letter door; common player retained.");
        }

        static void RequireSavedScenes(string operation)
        {
            if (Application.isBatchMode) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save all open scenes before " + operation + "; unsaved edits are not discarded.");
        }
        static Material LoadMaterial(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) throw new IOException("Missing shared material " + path);
            return material;
        }
        static long CountTriangles(Mesh mesh)
        { long count=0;for(int i=0;i<mesh.subMeshCount;i++)count+=(long)mesh.GetIndexCount(i)/3;return count; }
        static Material MakeMaterial(string name, Color color, Texture texture = null)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("DarkFantasy/Castle Prop Lit")); AssetDatabase.CreateAsset(material,path); }
            material.shader=Shader.Find("DarkFantasy/Castle Prop Lit");
            material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness",.08f);
            if (texture) material.SetTexture("_BaseMap",texture);
            material.enableInstancing = true; EditorUtility.SetDirty(material); return material;
        }
        static Mesh SharedCube()
        {
            string path = Root + "/Meshes/UnitBlock.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh) return mesh;
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one);
            pb.ToMesh(); pb.Refresh(); mesh = Object.Instantiate(pb.GetComponent<MeshFilter>().sharedMesh); mesh.name = "ProBuilder unit block";
            AssetDatabase.CreateAsset(mesh,path); Object.DestroyImmediate(pb.gameObject); return mesh;
        }
        static Transform Group(string name, Transform parent = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent ? parent : environment,false); return go.transform;
        }
        static GameObject Block(string name, Vector3 position, Vector3 size, Material material, bool collide = false, Transform parent = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent ? parent : environment,false);
            go.transform.localPosition=position; go.transform.localScale=size;
            go.AddComponent<MeshFilter>().sharedMesh=cube; go.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(collide)go.AddComponent<BoxCollider>();
            if(!parent)Register(go.GetComponent<MeshFilter>(),material);
            return go;
        }
        static void Register(MeshFilter mesh, Material material)
        {
            string key = material.name;
            if(!batches.TryGetValue(key,out var list))batches[key]=list=new List<MeshFilter>(); list.Add(mesh);
        }
        static void Solid(string name, Vector3 center, Vector3 size)
        { var go = new GameObject(name); go.transform.SetParent(environment,false); go.transform.localPosition=center; go.AddComponent<BoxCollider>().size=size; }
        static void Beam(string name,Vector3 a,Vector3 b,float width,Material material,Transform parent=null)
        {
            var go=Block(name,(a+b)*.5f,new Vector3(width,Vector3.Distance(a,b),width),material,false,parent);
            go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
        }
        static Vector3[] ArchPath(float width,float spring,float peak,int segments=14)
        {
            var points=new Vector3[segments+1];
            for(int i=0;i<=segments;i++)
            {
                float t=i/(float)segments, u=1-Mathf.Abs(t*2-1);
                points[i]=new Vector3(Mathf.Lerp(-width*.5f,width*.5f,t),spring+(peak-spring)*Mathf.Pow(Mathf.Sin(u*Mathf.PI*.5f),.72f),0);
            }
            return points;
        }
        static void Arch(string name,Vector3 origin,float width,float spring,float peak,float thickness,Material material,Quaternion rotation)
        {
            var pts=ArchPath(width,spring,peak);
            Beam(name+" left post",origin+rotation*new Vector3(-width*.5f,0,0),origin+rotation*pts[0],thickness,material);
            Beam(name+" right post",origin+rotation*new Vector3(width*.5f,0,0),origin+rotation*pts[^1],thickness,material);
            for(int i=1;i<pts.Length;i++)Beam(name+" pointed segment",origin+rotation*pts[i-1],origin+rotation*pts[i],thickness,material);
        }
        static void MainHall()
        {
            Solid("Main hall floor",new Vector3(0,-.25f,0),new Vector3(14,.5f,24));
            Block("Flagstone mortar bed",new Vector3(0,-.2f,0),new Vector3(14,.2f,24),floor);
            for(int z=0;z<12;z++)for(int x=0;x<7;x++)
                Block("Flagstone",new Vector3(-6+x*2,-.08f,-11+z*2),new Vector3(1.96f,.14f,1.96f),floor);
            for(int side=-1;side<=1;side+=2)
            {
                for(int row=0;row<9;row++)for(int col=0;col<12;col++)
                {
                    float y=.5f+row,z=-11+col*2;
                    bool window=side<0 && z>=-7 && z<=-3 && y<7;
                    bool stairs=side>0 && z>=5 && z<=7 && y<4.2f;
                    if(!window&&!stairs)Block("Wall ashlar",new Vector3(side*7.2f,y,z),new Vector3(.6f,.98f,1.98f),stone);
                }
                // Continuous solid collision has explicit gaps only at the real openings.
                if(side<0){Solid("Window side rear wall",new Vector3(-7.2f,4,4),new Vector3(.6f,8,16));Solid("Window side entry wall",new Vector3(-7.2f,4,-10),new Vector3(.6f,8,4));Solid("Window barrier",new Vector3(-7.2f,3.7f,-5),new Vector3(.15f,7.4f,6));Block("Left mortar rear",new Vector3(-7.55f,4,5),new Vector3(.15f,8,14),floor);Block("Left mortar entry",new Vector3(-7.55f,4,-10),new Vector3(.15f,8,4),floor);}
                else{Solid("Right wall before stairs",new Vector3(7.2f,4,-4),new Vector3(.6f,8,16));Solid("Right wall after stairs",new Vector3(7.2f,4,10),new Vector3(.6f,8,4));Solid("Stair opening header",new Vector3(7.2f,6.7f,6),new Vector3(.6f,4.6f,4));Block("Right mortar front",new Vector3(7.55f,4,-4),new Vector3(.15f,8,16),floor);Block("Right mortar rear",new Vector3(7.55f,4,10),new Vector3(.15f,8,4),floor);Block("Right mortar header",new Vector3(7.55f,6.7f,6),new Vector3(.15f,4.6f,4),floor);}
                Block("Upper gallery",new Vector3(side*6.25f,6.2f,0),new Vector3(1.55f,.4f,24),stone);
                Beam("Gallery upper rail",new Vector3(side*5.5f,7.4f,-12),new Vector3(side*5.5f,7.4f,12),.18f,stone);
                for(int i=0;i<=24;i++)Block("Gallery baluster",new Vector3(side*5.5f,6.85f,-12+i),new Vector3(.17f,1.1f,.17f),stone);
                foreach(float z in new[]{-11.8f,-6f,0f,6f,11.8f})
                {
                    Block("Buttress",new Vector3(side*6.75f,3.2f,z),new Vector3(.7f,6.4f,.7f),stone);
                    Block("Buttress foot",new Vector3(side*6.75f,.35f,z),new Vector3(1.0f,.7f,1.0f),floor);
                }
            }
            var profile=ArchPath(14,6.8f,13.2f,18);
            for(int i=1;i<profile.Length;i++)
            {
                var a=profile[i-1]+Vector3.back*12.3f;var b=profile[i]+Vector3.back*12.3f;
                var vertices=new[]{a,b,b+Vector3.forward*24.6f,a+Vector3.forward*24.6f};
                CustomMesh("Vault panel "+i,vertices,new[]{new Face(new[]{0,1,2,0,2,3})},stone);
            }
            foreach(float z in new[]{-12f,-6f,0f,6f,12f})for(int i=1;i<profile.Length;i++)Beam("Vault rib",profile[i-1]+Vector3.forward*z,profile[i]+Vector3.forward*z,.24f,floor);
            foreach(float z in new[]{-12.3f,12.3f})
            {
                Block("Solid end backing",new Vector3(0,4,z+(z>0?.25f:-.25f)),new Vector3(6.1f,8,.4f),stone);
                Block("End wall left",new Vector3(-5.1f,4,z),new Vector3(4.2f,8,.7f),stone,true);
                Block("End wall right",new Vector3(5.1f,4,z),new Vector3(4.2f,8,.7f),stone,true);
                Block("End wall crown",new Vector3(0,10.6f,z),new Vector3(14,5.3f,.7f),stone);
            }
        }
        static void CustomMesh(string name,IEnumerable<Vector3> positions,IEnumerable<Face> faces,Material material)
        {
            var pb=ProBuilderMesh.Create(positions,faces);pb.name=name;pb.transform.SetParent(environment,false);pb.ToMesh();pb.Refresh();
            var clone=Object.Instantiate(pb.GetComponent<MeshFilter>().sharedMesh);string path=Root+"/Meshes/Shape"+(geometryId++)+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing){EditorUtility.CopySerialized(clone,existing);Object.DestroyImmediate(clone);clone=existing;}else AssetDatabase.CreateAsset(clone,path);
            var go=new GameObject(name);go.transform.SetParent(environment,false);go.AddComponent<MeshFilter>().sharedMesh=clone;go.AddComponent<MeshRenderer>().sharedMaterial=material;Register(go.GetComponent<MeshFilter>(),material);Object.DestroyImmediate(pb.gameObject);
        }
        static void CombineArchitecture()
        {
            foreach(var pair in batches)
            {
                var filters=pair.Value.Where(m=>m).ToArray();if(filters.Length==0)continue;
                var combined=new Mesh{name="Castle architecture "+pair.Key,indexFormat=IndexFormat.UInt32};
                combined.CombineMeshes(filters.Select(m=>new CombineInstance{mesh=m.sharedMesh,transform=m.transform.localToWorldMatrix}).ToArray(),true,true);
                string path=Root+"/Meshes/Combined_"+pair.Key.Replace('/','_')+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing){EditorUtility.CopySerialized(combined,existing);Object.DestroyImmediate(combined);combined=existing;}else AssetDatabase.CreateAsset(combined,path);
                var go=new GameObject("Batched architecture | "+pair.Key);go.transform.SetParent(environment,false);go.AddComponent<MeshFilter>().sharedMesh=combined;go.AddComponent<MeshRenderer>().sharedMaterial=filters[0].GetComponent<MeshRenderer>().sharedMaterial;
                foreach(var filter in filters)
                {
                    if(filter.GetComponent<Collider>()){Object.DestroyImmediate(filter.GetComponent<MeshRenderer>());Object.DestroyImmediate(filter);}
                    else Object.DestroyImmediate(filter.gameObject);
                }
            }
        }
    }
}
