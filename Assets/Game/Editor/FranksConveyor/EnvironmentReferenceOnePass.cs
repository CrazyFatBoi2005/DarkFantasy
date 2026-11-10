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
    public static class EnvironmentReferenceOnePass
    {
        public const string RootName="Reference one | forest and valley";
        const string Art="Assets/Game/Art/EnvironmentReferenceOne";
        const string Nature="Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/";
        const string CutChild="Reference one | coast partition";
        public static float Coast(float z)
        {
            if(z<-110)return 8;
            if(z<-88)return 8+.6f*Mathf.Sin((z+110)*.13f);
            if(z<-74)return Mathf.Lerp(8.17f,11,Mathf.SmoothStep(0,1,(z+88)/14));
            return Mathf.Lerp(11,39,Mathf.SmoothStep(0,1,(z+74)/7));
        }
        static float SteppedCoast(float z)=>Coast(-110+Mathf.Floor((z+110)*2)*.5f);
        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Reference One Environment")]
        public static void Apply()
        {
            FenceSceneMigration.RequireLegacyScene();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)throw new InvalidOperationException("Need saved idle FranksConveyor");
            var roots=scene.GetRootGameObjects();
            if(!roots.Any(g=>g.name==ForestCliffReveal.RootName)||!roots.Any(g=>g.name==ForestApproachPass.RootName))throw new InvalidOperationException("Apply existing forest and coastline first");
            var rock=Required<Material>("Assets/Game/Art/FranksConveyor/Prop_Rocks.mat");
            var wood=Required<Material>("Assets/Game/Art/FranksFarmArchitecture/Old_oak.mat");
            Required<GameObject>(Nature+"Pine_1.fbx");Required<GameObject>(Nature+"Pine_2.fbx");
            Folder(Art);Folder(Art+"/Backups");
            string backup=AssetDatabase.GenerateUniqueAssetPath(Art+"/Backups/Before_reference_one.unity");
            if(!EditorSceneManager.SaveScene(scene,backup,true))throw new IOException("Backup failed");
            string run=Art+"/Pass_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");Folder(run);
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            try
            {
                var prior=roots.SingleOrDefault(g=>g.name==RootName);
                var root=new GameObject(RootName+" (building)");Undo.RegisterCreatedObjectUndo(root,"Reference one environment");
                var cuts=new List<Rect>();for(float z=-110;z<-67;z+=.5f)cuts.Add(new Rect(Coast(z),z,100-Coast(z),.5f));
                PartitionGround(roots,cuts.ToArray(),run);
                BuildCoast(root.transform,run,rock,wood);
                var water=WaterMaterial();
                Surface(root.transform,run,"River beneath spawn",new[]{new Vector3(8,-29.7f,-165),new Vector3(150,-29.7f,-165),new Vector3(8,-29.7f,165),new Vector3(150,-29.7f,165)},new[]{0,2,1,1,2,3},water,false);
                // These old river renderers lie at almost the same height. Keep any physics/audio components.
                foreach(var r in roots.Where(g=>g.name=="01 | Cliff and forest approach"||g.name==ForestCliffReveal.RootName).SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)))
                    if(r.name=="Distant river"||r.name=="River at cliff foot"){Undo.RecordObject(r,"Replace river visual");r.enabled=false;}
                BackWorld(root.transform,run,rock);
                var pines=new GameObject("Pines").transform;pines.SetParent(root.transform,false);
                var understory=new GameObject("Understory").transform;understory.SetParent(root.transform,false);
                Physics.SyncTransforms();int trees=0;
                for(int row=0;row<17;row++)for(int col=0;col<7;col++)
                {
                    float z=-106+row*4.25f+Mathf.Sin(col*17+row)*1.4f;
                    float x=-29+col*5.2f+Mathf.Cos(row*13+col)*1.7f;
                    float main=z<-89.36f?0:ForestApproachPass.RoadCentre(z),foot=z<-89.36f?0:ForestApproachPass.FootRouteCentre(z);
                    if(Mathf.Abs(x-main)<5||Mathf.Abs(x-foot)<2.8f||x>(z<-67?SteppedCoast(z):ForestCliffReveal.EdgeX(z))-3)continue;
                    float y=GroundHeight(x,z,scene);if(float.IsNaN(y))continue;
                    Prop(pines,(row+col)%3==0?"Pine_2":"Pine_1",new Vector3(x,y,z),10+(row*7+col*3)%7,row*41+col*73);trees++;
                    if((row+col)%2==0)Prop(understory,"Bush_Common",new Vector3(x+1,y,z+.8f),1.1f+(col%3)*.3f,row*27);
                }
                // Tall trunks stand outside both lanes; only their upper crowns cover the cart corridor.
                foreach(float z in new[]{-83f,-76f,-69f,-62f,-55f,-48f})foreach(float side in new[]{-1f,1f})
                {
                    float x=ForestApproachPass.RoadCentre(z)+side*5.2f;
                    if(Mathf.Abs(x-ForestApproachPass.FootRouteCentre(z))<3||x>(z<-67?SteppedCoast(z):ForestCliffReveal.EdgeX(z))-2.5f)continue;
                    float y=GroundHeight(x,z,scene);if(float.IsNaN(y))continue;
                    Prop(pines,"Pine_2",new Vector3(x,y,z),18+(int)(-z)%3,z*11);trees++;
                }
                // Background grove closes the world behind the portal; it is not an additional playable road.
                for(int i=0;i<25;i++){float x=-39+(i%9)*5.5f,z=-120-(i/9)*8;Prop(pines,i%3==0?"Pine_2":"Pine_1",new Vector3(x,BackHeight(x,z),z),12+i%6,i*137);trees++;}
                DisableUnsupportedScenery(roots);
                var arrival=roots.Single(g=>g.name=="Portal arrival | art pass");
                foreach(Transform part in arrival.transform)
                    if(part.name.StartsWith("Roadside boundary ")||part.name.StartsWith("Boundary cap "))
                    {Undo.RecordObject(part.gameObject,"Superseded apron wall; visible coast rail supplies boundary");part.gameObject.SetActive(false);}
                if(prior!=null)Undo.DestroyObjectImmediate(prior);root.name=RootName;
                AssetDatabase.SaveAssets();Physics.SyncTransforms();Undo.CollapseUndoOperations(undo);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                File.WriteAllText(run+"/handoff.txt","Backup "+backup+"\nTrees "+trees+". Coast x8..39 at z[-110,-67], river y-29.7. Existing road centres unchanged. Original affected source renderers/colliders retained disabled; owned child holds clipped equivalent. Validate route, spawn and guard in Play; no runtime PASS claimed.");
                Debug.Log("[DarkFantasy] Reference one environment applied: "+trees+" pines, actual spawn cliff, river and back-world; validate both routes and boundary.");
            }catch{Undo.RevertAllDownToGroup(undo);throw;}
        }
        static void PartitionGround(GameObject[] roots,Rect[] cuts,string run)
        {
            var filters=roots.Where(g=>g.name==ForestCliffReveal.RootName||g.name==ForestApproachPass.RootName||g.name=="Portal arrival | art pass")
                .SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true)).Where(f=>f.gameObject.activeInHierarchy&&
                (f.name=="Exposed cliff face"||f.name=="Retained plateau floor"||f.name=="Ground R1 | partitioned visual"||(f.name=="Forest road and undulating shoulders"||f.name=="Forest_road_and_undulating_shoulders")||f.name.StartsWith("Portal soil margin")||f.name.StartsWith("Portal_soil_margin")||f.name=="Continuous textured portal ground")).ToArray();
            int index=0;
            foreach(var f in filters)
            {
                var renderer=f.GetComponent<MeshRenderer>();var collider=f.GetComponent<MeshCollider>();if(renderer==null)continue;
                var b=renderer.bounds;if(b.max.z<=-110||b.min.z>=-67||b.max.x<7)continue;
                var old=f.transform.Find(CutChild);bool render=old!=null?old.GetComponent<MeshRenderer>().enabled:renderer.enabled;
                bool collide=old!=null?old.GetComponent<MeshCollider>()!=null:collider!=null&&collider.enabled;
                if(old!=null)Undo.DestroyObjectImmediate(old.gameObject);
                var mesh=GroundSurfacePartition.SubtractXZ(f.sharedMesh,f.transform.localToWorldMatrix,cuts);AssetDatabase.CreateAsset(mesh,run+"/Coast_visual_"+index+".asset");
                var child=new GameObject(CutChild);child.transform.SetParent(f.transform,false);Undo.RegisterCreatedObjectUndo(child,"Coast partition");child.layer=f.gameObject.layer;
                child.AddComponent<MeshFilter>().sharedMesh=mesh;var r=child.AddComponent<MeshRenderer>();r.sharedMaterials=renderer.sharedMaterials;r.enabled=render;r.shadowCastingMode=renderer.shadowCastingMode;
                if(collide&&collider!=null){var collision=GroundSurfacePartition.SubtractXZ(collider.sharedMesh,f.transform.localToWorldMatrix,cuts);AssetDatabase.CreateAsset(collision,run+"/Coast_collision_"+index+".asset");child.AddComponent<MeshCollider>().sharedMesh=collision;Undo.RecordObject(collider,"Preserve source collision disabled");collider.enabled=false;}
                Undo.RecordObject(renderer,"Preserve source render disabled");renderer.enabled=false;index++;
            }
        }
        static void BuildCoast(Transform root,string run,Material rock,Material wood)
        {
            var v=new List<Vector3>();var t=new List<int>();
            for(float z=-162;z<-67;z+=.5f)
            {
                float x=Coast(z),top=z<-110?BackHeight(8,z):.04f;int a=v.Count;
                v.AddRange(new[]{new Vector3(x,top,z),new Vector3(x,-12,z),new Vector3(x+3,-30,z),new Vector3(x,top,z+.5f),new Vector3(x,-12,z+.5f),new Vector3(x+3,-30,z+.5f)});
                t.AddRange(new[]{a,a+3,a+1,a+1,a+3,a+4,a+1,a+4,a+2,a+2,a+4,a+5});
                {float next=Coast(z+.5f);if(Mathf.Abs(next-x)>.001f){int k=v.Count;v.AddRange(new[]{new Vector3(x,top,z+.5f),new Vector3(next,top,z+.5f),new Vector3(x,-12,z+.5f),new Vector3(next,-12,z+.5f),new Vector3(x+3,-30,z+.5f),new Vector3(next+3,-30,z+.5f)});if(next>x)t.AddRange(new[]{k,k+1,k+2,k+1,k+3,k+2,k+2,k+3,k+4,k+3,k+5,k+4});else t.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3,k+2,k+4,k+3,k+3,k+4,k+5});}}
            }
            Surface(root,run,"Spawn cliff layered rock face",v.ToArray(),t.ToArray(),rock,false);
            for(float z=-161;z<-69;z+=2)
            {
                float x=SteppedCoast(z)-.65f,ground=z<-110?BackHeight(8,z):0;var a=new Vector3(x,ground+.82f,z);var b=new Vector3(SteppedCoast(z+2)-.65f,(z+2<-110?BackHeight(8,z+2):0)+.82f,z+2);
                Beam(root,"Weathered cliff rail",a,b,.16f,wood,false);Beam(root,"Cliff post",new Vector3(x,ground,z),new Vector3(x,ground+1.05f,z),.22f,wood,false);
                var guard=new GameObject("Visible rail boundary collider");guard.transform.SetParent(root);guard.transform.position=(a+b)*.5f-Vector3.up*.2f;guard.transform.rotation=Quaternion.LookRotation(b-a);guard.AddComponent<BoxCollider>().size=new Vector3(.26f,1.3f,Vector3.Distance(a,b)+.15f);
            }
        }
        static float BackHeight(float x,float z)=>Mathf.Max(0,(-z-112)*.18f)+Mathf.Max(0,(-x-16)*.27f);
        static void BackWorld(Transform root,string run,Material rock)
        {
            var v=new List<Vector3>();var t=new List<int>();const int cols=15,rows=14;
            for(int row=0;row<rows;row++)for(int col=0;col<cols;col++)
            {float x=Mathf.Lerp(-55,8,col/(float)(cols-1)),z=Mathf.Lerp(-162,-110,row/(float)(rows-1));v.Add(new Vector3(x,BackHeight(x,z),z));if(row<rows-1&&col<cols-1){int a=row*cols+col;t.AddRange(new[]{a,a+cols,a+1,a+1,a+cols,a+cols+1});}}
            Surface(root,run,"Ground beyond portal",v.ToArray(),t.ToArray(),GroundRoadR1.Material(),true);
            // Three offset ridges establish distance with real silhouettes, without a global fog change.
            for(int ridge=0;ridge<3;ridge++)
            {
                v.Clear();t.Clear();float x=155+ridge*55;
                for(int i=0;i<22;i++){float z=-205+i*19;float height=-17+ridge*8+Mathf.PerlinNoise(i*.27f+ridge*9,3)*24;v.Add(new Vector3(x+Mathf.Sin(i*.9f)*9,height,z));v.Add(new Vector3(x+30,-45,z));if(i<21){int a=i*2;t.AddRange(new[]{a,a+1,a+2,a+1,a+3,a+2});}}
                Surface(root,run,"Far valley ridge "+ridge,v.ToArray(),t.ToArray(),rock,false);
            }
            for(int i=0;i<15;i++)
            {
                Vector3 p=new Vector3(-35-(i%3)*3,-2,-111+i*5.1f);
                Prop(root,"Rock_Medium_3",p,8+i%4,i*47);
                var boundary=new GameObject("Western rock boundary");boundary.transform.SetParent(root);boundary.transform.position=p+Vector3.up*3;
                boundary.AddComponent<BoxCollider>().size=new Vector3(4,6,5.5f);
            }
        }
        public static void CleanupUnsupportedCoast()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Need saved idle FranksConveyor");
            DisableUnsupportedScenery(scene.GetRootGameObjects());
            Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            Debug.Log("[DarkFantasy] Unsupported old coast scenery disabled; new river/route unchanged.");
        }
        static void DisableUnsupportedScenery(GameObject[] roots)
        {
            foreach(var root in roots.Where(g=>g.name==ForestApproachPass.RootName||g.name=="01 | Cliff and forest approach"||g.name=="14 | Worn earth vegetation and wind"||g.name=="Portal arrival | art pass"))foreach(Transform t in root.transform)
            {
                if(!(t.name.StartsWith("Arrival grove ")||t.name.StartsWith("Arrival verge rock ")||t.name.StartsWith("Arrival verge tuft ")||t.name.StartsWith("Forest Rock_")||t.name.StartsWith("Forest Pine")||t.name.StartsWith("Pine")||t.name.StartsWith("Forest Bush")||t.name.StartsWith("Forest Grass")||t.name.StartsWith("Rock")||t.name.StartsWith("Grass")||t.name.StartsWith("Bush")))continue;
                if(t.position.z>=-110&&t.position.z<-67&&t.position.x>SteppedCoast(t.position.z)-.5f){Undo.RecordObject(t.gameObject,"Disable unsupported scenery");t.gameObject.SetActive(false);}
            }
        }
        static float GroundHeight(float x,float z,Scene scene)
        {var hits=Physics.RaycastAll(new Vector3(x,6,z),Vector3.down,10,~0,QueryTriggerInteraction.Ignore).Where(h=>h.collider.gameObject.scene==scene&&h.normal.y>.8f&&h.point.y<2).OrderByDescending(h=>h.point.y).ToArray();return hits.Length==0?float.NaN:hits[0].point.y;}
        static void Prop(Transform root,string model,Vector3 bottom,float height,float yaw)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(Required<GameObject>(Nature+model+".fbx"),root);go.name=model;go.transform.Rotate(0,yaw,0);var rr=go.GetComponentsInChildren<Renderer>();var b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);go.transform.localScale*=height/Mathf.Max(.01f,b.size.y);b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);go.transform.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var r in rr)r.sharedMaterials=r.sharedMaterials.Select(m=>m==null?null:Required<Material>("Assets/Game/Art/FranksConveyor/Prop_"+m.name.Replace('/','_')+".mat")).ToArray();foreach(var c in go.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);
        }
        static Material WaterMaterial(){var shader=Shader.Find("DarkFantasy/Reference One River");if(shader==null)throw new InvalidOperationException("River shader missing");string p=Art+"/River.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m==null){m=new Material(shader);AssetDatabase.CreateAsset(m,p);}m.shader=shader;return m;}
        static void Surface(Transform root,string run,string name,Vector3[] v,int[] t,Material mat,bool collision)
        {
            Vector2[] projected=null;
            if(name.Contains("cliff")||name.Contains("ridge"))
            {
                // Every face uses its dominant-axis projection, including constant-Z coast connectors.
                var expanded=new Vector3[t.Length];projected=new Vector2[t.Length];
                for(int i=0;i<t.Length;i+=3)
                {
                    Vector3 normal=Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]).normalized;
                    for(int j=0;j<3;j++){Vector3 p=v[t[i+j]];expanded[i+j]=p;projected[i+j]=(Mathf.Abs(normal.x)>=Mathf.Abs(normal.z)?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*.15f;}
                }
                v=expanded;t=Enumerable.Range(0,v.Length).ToArray();
            }
            var m=new Mesh{name=name};if(v.Length>65535)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;m.vertices=v;m.triangles=t;m.uv=projected??v.Select(p=>name=="Ground beyond portal"?new Vector2(999,p.z):new Vector2(p.x*.2f,p.z*.2f)).ToArray();m.uv2=v.Select(p=>new Vector2(999,2.8f)).ToArray();m.RecalculateNormals();m.RecalculateBounds();AssetDatabase.CreateAsset(m,run+"/"+name.Replace(' ','_')+".asset");var g=new GameObject(name);g.transform.SetParent(root);g.AddComponent<MeshFilter>().sharedMesh=m;g.AddComponent<MeshRenderer>().sharedMaterial=mat;if(collision)g.AddComponent<MeshCollider>().sharedMesh=m;}
        static void Beam(Transform root,string name,Vector3 a,Vector3 b,float width,Material mat,bool collision){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root);g.transform.position=(a+b)*.5f;g.transform.localScale=new Vector3(width,Vector3.Distance(a,b),width);g.transform.rotation=Quaternion.FromToRotation(Vector3.up,b-a);g.GetComponent<Renderer>().sharedMaterial=mat;if(!collision)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());}
        static T Required<T>(string path)where T:UnityEngine.Object{var a=AssetDatabase.LoadAssetAtPath<T>(path);if(a==null)throw new InvalidOperationException("Missing "+path);return a;}
        static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;string parent=Path.GetDirectoryName(p).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(p));}
    }
}
