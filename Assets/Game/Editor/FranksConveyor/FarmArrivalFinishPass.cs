using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmArrivalFinishPass
    {
        const string ScenePath="Assets/Game/Scenes/FranksConveyor.unity";
        const string Review="output/coastal-review/";
        const string Architecture="Assets/Game/Art/FranksFarmArchitecture/";
        const string Art="Assets/Game/Art/FarmArrivalFinish";
        public static void Apply()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var all=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string n)=>all.Single(t=>t && t.name==n && t.gameObject.activeInHierarchy);
            var ground=Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();
            File.Copy(scene.path,Review+"BeforeArrivalFinish.unity",true);
            if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder("Assets/Game/Art","FarmArrivalFinish");
            Physics.SyncTransforms();
            var bench=Find("Bench seat");
            var seat=bench.GetComponent<Renderer>().bounds;
            var hardware=AssetDatabase.LoadAssetAtPath<Material>(Architecture+"Black_iron.mat");
            var oak=AssetDatabase.LoadAssetAtPath<Material>(Architecture+"Old_oak.mat");
            var limestone=AssetDatabase.LoadAssetAtPath<Material>(Architecture+"Weathered_limestone.mat");
            var fenceWood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FarmFences/AshWood.mat");
            var root=Group(bench.parent,"Headland bench | oak and hewn stone",seat.center,Quaternion.LookRotation(Vector3.right));

            Vector3 GroundAt(Vector3 p)
            {
                if (!ground.Raycast(new Ray(new Vector3(p.x,50,p.z),Vector3.down),out var hit,120))
                    throw new InvalidOperationException("Missing terrain under "+p);
                return hit.point;
            }
            for (int i=0;i<3;i++)
                Block(root,"Oak seat board "+(i+1),new Vector3(0,(i%2)*.004f,.21f*(i-1)),
                    new Vector3(2.50f-(i==0?.035f:0),.134f,.201f),fenceWood,false,Quaternion.Euler(0,.19f*(i-1),0));
            var surface=root.gameObject.AddComponent<BoxCollider>();
            surface.size=new Vector3(2.5f,.134f,.63f);
            foreach(string suffix in new[]{"2.1","3.9"})
            {
                var prior=Find("Bench support "+suffix);
                var p=root.InverseTransformPoint(prior.position);
                Block(root,"Chiselled limestone pier",new Vector3(p.x,-.383f,0),
                    new Vector3(.288f,.61f,.465f),limestone,true,Quaternion.Euler(0,3.1f*Mathf.Sign(p.x),0));
                Block(root,"Dark iron strap",new Vector3(p.x,.071f,0),new Vector3(.041f,.014f,.62f),hardware,false);
                Object.DestroyImmediate(prior.gameObject);
            }
            Object.DestroyImmediate(bench.gameObject);
            var seated=Group(root,"Seat body anchor",GroundAt(seat.center+root.forward*.21f)+Vector3.up*.03f,root.rotation);
            var standing=Group(root,"Stand clear of the front boards",GroundAt(seat.center+root.forward*.97f)+Vector3.up*.08f,root.rotation);
            root.gameObject.AddComponent<FarmBenchSeat>().Configure(seated,standing,surface);
            FitBench(root,seated,surface);
            root.gameObject.AddComponent<ConveyorInteraction>().Configure(FarmAction.Rest,"сесть на скамейку",null);
            Physics.SyncTransforms();

            var soffit=Find("Porch join | sealed oak soffit").GetComponent<Renderer>().bounds;
            var shell=Find("Meshy porch | fitted main entrance").GetComponent<Renderer>().bounds;
            var trim=Group(Find("Porch join | sealed oak soffit").parent,"Porch | oak eave returns and flashing",Vector3.zero,Quaternion.identity);
            foreach(bool west in new[]{false,true})
            {
                float a=west?shell.min.x-.095f:soffit.max.x-.07f;
                float b=west?soffit.min.x+.07f:shell.max.x+.095f;
                Block(trim,"Closed oak eave return",new Vector3((a+b)*.5f,soffit.max.y+.61f,soffit.center.z),
                    new Vector3(b-a,.125f,soffit.size.z-.04f),oak,false);
            }
            Block(trim,"Rear flashing at facade",new Vector3(soffit.center.x,soffit.max.y+.61f,-.25f),
                new Vector3(soffit.size.x,.12f,.46f),oak,false);

            var repairs=new List<string>();
            foreach(string name in new[]{"Dressed portal masonry","Weathered coping","Weathered headland parapet"})
            {
                var segments=all.Where(t=>t && t.gameObject.activeInHierarchy && t.name==name && t.GetComponent<Renderer>().enabled)
                    .OrderBy(t=>t.position.z).ToArray();
                if(segments.Length<4) throw new InvalidOperationException("Expected active adjoining wall segments: "+name);
                JoinWall(segments,name);
                repairs.Add($"Joined {segments.Length} spans of {name}; existing colliders retained.");
            }

            var road=Object.FindObjectsByType<WaypointPath>().Single(p=>p.name=="Main approach");
            if (!WaypointPathEditor.TrySampleCenterline(road.Points.Select(p=>p.position).ToArray(),
                float.MaxValue,.65f,out var route,out var error,road.Smoothness)) throw new InvalidOperationException(error);
            foreach(var tree in all.Where(t=>t && t.gameObject.activeInHierarchy && t.position.z is < -110 and > -166 &&
                (t.name.StartsWith("Pine_") || t.name.StartsWith("Fir_") || t.name.StartsWith("Birch_") || t.name.StartsWith("Oak_"))))
            {
                var n=route.OrderBy(p=>Horizontal(p-tree.position).sqrMagnitude).First();
                float d=Horizontal(n-tree.position).magnitude;
                if (d>=2.8f) continue;
                var p=tree.position+Vector3.left*(3.2f+d);
                var h=GroundAt(p);
                float oldY=GroundAt(tree.position).y;
                repairs.Add($"{tree.parent.name}/{tree.name} : {tree.position:F2} → {new Vector3(p.x,h.y+tree.position.y-oldY,p.z):F2}");
                tree.position = new Vector3(p.x,h.y+tree.position.y-oldY,p.z);
            }
            FinishVista(Find("Water | cliff breaking waves"));
            File.WriteAllLines(Review+"surface-repairs.txt",repairs);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save farm arrival.");
        }

        private static Vector3 Horizontal(Vector3 p)=>new Vector3(p.x,0,p.z);
        private static Transform Group(Transform parent,string name,Vector3 p,Quaternion rotation)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);t.SetPositionAndRotation(p,rotation);return t;
        }

        internal static void FitBench(Transform root, Transform seated, BoxCollider seat)
        {
            var piers = root.Cast<Transform>().Where(child => child.GetComponent<BoxCollider>() != null);
            float bottom = piers.Min(pier => pier.localPosition.y - pier.localScale.y * .5f);
            float top = seat.center.y + seat.size.y * .5f;
            float topForWatcher = root.InverseTransformPoint(seated.position + Vector3.up * .47f).y;
            var factor = new Vector3(1.72f / seat.size.x, (topForWatcher - bottom) / (top - bottom), .45f / seat.size.z);

            foreach (Transform child in root)
            {
                if (!child.TryGetComponent<MeshRenderer>(out _)) continue;
                Vector3 fromGround = child.localPosition - Vector3.up * bottom;
                child.localPosition = Vector3.up * bottom + Vector3.Scale(fromGround, factor);
                child.localScale = Vector3.Scale(child.localScale, factor);
            }
            seat.center = Vector3.up * bottom + Vector3.Scale(seat.center - Vector3.up * bottom, factor);
            seat.size = Vector3.Scale(seat.size, factor);
        }

        private static Transform Block(Transform parent,string name,Vector3 local,Vector3 size,Material material,bool solid,Quaternion rotation=default)
        {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var t=piece.transform;
            piece.name=name;t.SetParent(parent,false);t.localPosition=local;
            t.localRotation=rotation==default?Quaternion.identity:rotation;
            t.localScale=size;
            if(!solid)Object.DestroyImmediate(piece.GetComponent<BoxCollider>());
            piece.GetComponent<MeshRenderer>().sharedMaterial=material;
            return t;
        }

        private static void JoinWall(Transform[] segments,string name)
        {
            var parent=segments[0].parent;
            var owner=Group(parent,name+" | continuous stonework",Vector3.zero,Quaternion.identity);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            var sections=new Vector3[segments.Length+1,4];
            for(int i=0;i<=segments.Length;i++)
            for(int j=0;j<4;j++)
            {
                Vector3 End(Transform t,float sign)
                {
                    float z=sign*Mathf.Sign(t.forward.z);
                    return t.TransformPoint(new Vector3((j is 0 or 3 ? -.5f:.5f)*Mathf.Sign(t.right.x),
                        j<2?-.5f:.5f,z));
                }
                Vector3 p=i==0?End(segments[0],-.5f):i==segments.Length?End(segments[^1],.5f)
                    :(End(segments[i-1],.5f)+End(segments[i],-.5f))*.5f;
                sections[i,j]=owner.InverseTransformPoint(p);
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u)
            {
                int v=vertices.Count;vertices.AddRange(new[]{a,b,c,d});triangles.AddRange(new[]{v,v+2,v+1,v,v+3,v+2});
                float dx=Vector3.Distance(a,b),dy=Vector3.Distance(b,c);
                uv.AddRange(new[]{new Vector2(u,0),new Vector2(u+dx,0),new Vector2(u+dx,dy),new Vector2(u,dy)});
            }
            for(int i=0;i<segments.Length;i++)
            for(int j=0;j<4;j++)
            {
                int k=(j+1)%4;
                Face(sections[i,j],sections[i+1,j],sections[i+1,k],sections[i,k],(i*.537f)%1);
            }
            Face(sections[0,0],sections[0,1],sections[0,2],sections[0,3],0);
            int last=segments.Length;
            Face(sections[last,3],sections[last,2],sections[last,1],sections[last,0],0);
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh,Art+"/"+name+".asset");
            owner.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            owner.gameObject.AddComponent<MeshRenderer>().sharedMaterial=segments[0].GetComponent<Renderer>().sharedMaterial;
            foreach(var t in segments)
            {
                if (t.GetComponent<Collider>())
                { Object.DestroyImmediate(t.GetComponent<Renderer>()); Object.DestroyImmediate(t.GetComponent<MeshFilter>()); }
                else Object.DestroyImmediate(t.gameObject);
            }
        }

        private static void FinishVista(Transform water)
        {
            var r=water.Find("Distant ships | two painted cards").GetComponent<MeshFilter>();
            var mesh=Object.Instantiate(r.sharedMesh);mesh.name="Coastal ships | readable from the entry";
            var points=mesh.vertices;
            var schedule=new List<Vector2>();mesh.GetUVs(1,schedule);
            for(int i=0;i<4;i++){points[i]+=new Vector3(-22,0,-59);schedule[i]=new Vector2(.101f,1);}
            var b=mesh.bounds;b.Encapsulate(new Vector3(64f,-29.65f,-125));b.Encapsulate(new Vector3(64f,-22.65f,-81));
            mesh.vertices=points;mesh.SetUVs(1,schedule);mesh.bounds=b;
            AssetDatabase.CreateAsset(mesh,Art+"/Coastal ships.asset");r.sharedMesh=mesh;
            var rock=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/Rock_Medium_3.fbx");
            var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Prop_Rocks.mat");
            var islet=Group(water,"Offshore skerries",new Vector3(85,-28.8f,-90),Quaternion.identity);
            for(int i=0;i<4;i++)
            {
                var shard=(GameObject)PrefabUtility.InstantiatePrefab(rock,islet);
                shard.name="Weathered rock above water";
                shard.transform.localPosition=new Vector3(i*2.1f,0,-i*3.15f);
                shard.transform.localRotation=Quaternion.Euler(i*7f,i*47f,i*9f)*shard.transform.localRotation;
                shard.transform.localScale*=7f-i*1.15f;
                foreach(var render in shard.GetComponentsInChildren<MeshRenderer>()) render.sharedMaterial=stone;
                foreach(var collider in shard.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
            }
        }
    }
}
