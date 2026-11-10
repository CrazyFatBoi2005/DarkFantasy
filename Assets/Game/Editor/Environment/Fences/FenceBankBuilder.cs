using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FenceBankBuilder
    {
        const string Dir = "Assets/Game/Art/FarmFences";
        const string Out = "output/farm-fences";
        static double next;
        static FenceBankBuilder() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < next) return;
            next=EditorApplication.timeSinceStartup+1;
            if(!File.Exists(Out+"/request.txt"))return;
            string action=File.ReadAllText(Out+"/request.txt").Trim(); File.Delete(Out+"/request.txt");
            try { if(action=="build") Build(); else if(action=="inventory") Inventory(); else if(action=="details") Details(); else if(action=="audit") FenceSceneMigration.Audit(); else if(action=="migrate") FenceSceneMigration.Apply(); else if(action=="refresh") AssetDatabase.Refresh(); else if(action=="validate") FenceSceneMigration.Validate(); else if(action=="cleanup") FenceSceneMigration.CleanLegacyColliders(); else if(action=="capture") CaptureInstalled(); else throw new Exception("Unknown action");
                File.WriteAllText(Out+"/result.txt",DateTime.UtcNow.ToString("O")+" "+action+" OK"); }
            catch(Exception e){File.WriteAllText(Out+"/result.txt",e.ToString()); Debug.LogException(e);}
        }
        static void Inventory()
        {
            var scene=SceneManager.GetActiveScene();
            var lines=new List<string>{scene.path+" dirty="+scene.isDirty};
            foreach(var t in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
                if(t.name.IndexOf("fence",StringComparison.OrdinalIgnoreCase)>=0 || t.name.IndexOf("railing",StringComparison.OrdinalIgnoreCase)>=0)
                {
                    string path=t.name;for(var p=t.parent;p;p=p.parent)path=p.name+"/"+path;
                    lines.Add(path+" | pos="+t.position+" rot="+t.eulerAngles+" scale="+t.lossyScale+" prefab="+PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject));
                }
            File.WriteAllLines(Out+"/inventory.txt",lines);
        }
        static void Details()
        {
            var lines=new List<string>();
            foreach(var r in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)))
            {
                string n=r.name.ToLowerInvariant();
                if(!(n.Contains("rail")||n.Contains("fence")||n.Contains("post")||n.Contains("pen side")||n.Contains("palisade")))continue;
                string path=r.name;for(var p=r.transform.parent;p;p=p.parent)path=p.name+"/"+path;
                lines.Add(path+" | active="+(r.enabled&&r.gameObject.activeInHierarchy)+" | materials="+string.Join(",",r.sharedMaterials.Select(m=>m?m.name:"null"))+" | pos="+r.transform.position+" | scale="+r.transform.lossyScale+" | mesh="+(r.GetComponent<MeshFilter>()?r.GetComponent<MeshFilter>().sharedMesh.name:"none"));
            }
            File.WriteAllLines(Out+"/details.txt",lines);
        }
        static void Set(UnityEngine.Object target,string field,UnityEngine.Object value)
        {var so=new SerializedObject(target);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
        static Mesh Beam(int variant,int rail,float length,float thickness,float depth)
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            Vector3 Ring(int i,int corner)
            {
                float t=i/6f;
                float bend=Mathf.Sin(t*Mathf.PI)*(.018f+variant*.004f)*Mathf.Sin(variant*1.73f+rail*2.1f+t*4);
                float z=Mathf.Sin(t*Mathf.PI)*.012f*Mathf.Cos(variant+rail+t*3);
                float w=thickness*(1+.12f*Mathf.Sin(i*1.8f+variant+rail));
                return new Vector3(t*length,bend+((corner==0||corner==3)?-w:w)*.5f,z+(corner<2?-depth:depth)*.5f);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u0,float u1,float v0,float v1,bool flip=false)
            {
                int k=vertices.Count;vertices.AddRange(new[]{a,b,c,d});
                uv.AddRange(new[]{new Vector2(u0,v0),new Vector2(u1,v0),new Vector2(u1,v1),new Vector2(u0,v1)});
                tris.AddRange(flip?new[]{k,k+2,k+1,k,k+3,k+2}:new[]{k,k+1,k+2,k,k+2,k+3});
            }
            float strip=(variant*3+rail)%12/12f;
            for(int i=0;i<6;i++)for(int c=0;c<4;c++)
                Quad(Ring(i,c),Ring(i+1,c),Ring(i+1,(c+1)%4),Ring(i,(c+1)%4),i/6f,(i+1)/6f,strip,strip+.07f,true);
            Quad(Ring(0,3),Ring(0,2),Ring(0,1),Ring(0,0),0,.1f,0,.1f);
            Quad(Ring(6,0),Ring(6,1),Ring(6,2),Ring(6,3),0,.1f,0,.1f);
            var m=new Mesh{name="Hand hewn timber"};m.SetVertices(vertices);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.RecalculateNormals();m.RecalculateBounds();return m;
        }
        static T Store<T>(T asset,string path) where T:UnityEngine.Object
        {
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(existing){EditorUtility.CopySerialized(asset,existing);UnityEngine.Object.DestroyImmediate(asset);EditorUtility.SetDirty(existing);return existing;}
            AssetDatabase.CreateAsset(asset,path);return asset;
        }
        static GameObject Member(string name,Mesh mesh,Material mat,Transform parent)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return go;
        }
        [MenuItem("Dark Fantasy/Environment/Build Farm Fence Bank")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);Directory.CreateDirectory(Out);AssetDatabase.Refresh();
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"/Wood.png");if(!texture)throw new Exception("Wood.png missing");
            var importer=(TextureImporter)AssetImporter.GetAtPath(Dir+"/Wood.png");
            importer.filterMode=FilterMode.Point;importer.wrapMode=TextureWrapMode.Repeat;importer.maxTextureSize=512;
            importer.mipmapEnabled=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.name="Ash wood";mat.SetTexture("_BaseMap",texture);mat.SetFloat("_Smoothness",.05f);
            mat=Store(mat,Dir+"/AshWood.mat");
            var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Fence assets");SceneManager.MoveGameObjectToScene(root,scene);
            try
            {
                var sections=new GameObject[8];
                for(int v=0;v<8;v++)
                {
                    var go=new GameObject("FenceSection_"+(v+1).ToString("00"));go.transform.SetParent(root.transform,false);
                    var rails=new Transform[3];
                    for(int r=0;r<3;r++)
                    {
                        var mesh=Store(Beam(v,r,2.4f,.14f,.085f),Dir+"/Rail_"+v+"_"+r+".asset");
                        var member=Member("Rail_"+r,mesh,mat,go.transform);rails[r]=member.transform;member.transform.localPosition=new Vector3(0,.26f+r*.36f,0);
                        var box=member.AddComponent<BoxCollider>();box.center=new Vector3(1.2f,0,0);box.size=new Vector3(2.4f,.16f,.09f);
                    }
                    var section=go.AddComponent<FenceSection>();var so=new SerializedObject(section);var list=so.FindProperty("rails");list.arraySize=3;
                    for(int r=0;r<3;r++)list.GetArrayElementAtIndex(r).objectReferenceValue=rails[r];so.ApplyModifiedPropertiesWithoutUndo();
                    sections[v]=PrefabUtility.SaveAsPrefabAsset(go,Dir+"/"+go.name+".prefab");UnityEngine.Object.DestroyImmediate(go);
                }
                var post=new GameObject("FencePost");post.transform.SetParent(root.transform,false);
                var postMesh=Store(Beam(2,0,1.2f,.18f,.18f),Dir+"/PostMesh.asset");
                var wood=Member("Timber",postMesh,mat,post.transform);wood.transform.localRotation=Quaternion.Euler(0,0,90);
                var collider=post.AddComponent<BoxCollider>();collider.center=new Vector3(0,.6f,0);collider.size=new Vector3(.2f,1.2f,.2f);
                var postAsset=PrefabUtility.SaveAsPrefabAsset(post,Dir+"/FencePost.prefab");UnityEngine.Object.DestroyImmediate(post);
                var bank=AssetDatabase.LoadAssetAtPath<FenceBank>(Dir+"/FarmFenceBank.asset");if(!bank){bank=ScriptableObject.CreateInstance<FenceBank>();AssetDatabase.CreateAsset(bank,Dir+"/FarmFenceBank.asset");}
                var bs=new SerializedObject(bank);bs.FindProperty("sections").arraySize=8;for(int i=0;i<8;i++)bs.FindProperty("sections").GetArrayElementAtIndex(i).objectReferenceValue=sections[i];bs.FindProperty("post").objectReferenceValue=postAsset;bs.ApplyModifiedPropertiesWithoutUndo();
                var routeGO=new GameObject("FarmFenceRoute");routeGO.transform.SetParent(root.transform,false);var route=routeGO.AddComponent<FenceRoute>();Set(route,"bank",bank);
                var rs=new SerializedObject(route);rs.FindProperty("points").arraySize=3;rs.FindProperty("snapToGround").boolValue=false;
                for(int i=0;i<3;i++){var p=new GameObject("Point "+i);p.transform.SetParent(routeGO.transform,false);p.transform.localPosition=new Vector3(i*4.8f,i==2?.6f:0,0);p.AddComponent<FencePoint>();rs.FindProperty("points").GetArrayElementAtIndex(i).objectReferenceValue=p.transform;}rs.ApplyModifiedPropertiesWithoutUndo();
                FenceRouteEditor.Build(route);
                PrefabUtility.SaveAsPrefabAsset(routeGO,Dir+"/FarmFenceRoute.prefab");
                // Demonstration prefab remains standalone; terrain references are assigned on the scene instance.
                AssetDatabase.SaveAssets();
                Capture(routeGO,scene,Out+"/bank-preview.png");
                File.WriteAllText(Out+"/build.txt","8 sections, 24 rail meshes, shared post, 1 material/texture, bank and reusable route prefab. Preview uses authored heights; scene unchanged.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
            Debug.Log("[DarkFantasy] Farm fence bank: 8 sections + post + route prefab saved.");
        }
        static void CaptureInstalled()
        {
            var scene=SceneManager.GetActiveScene();
            var positions=new[]{new Vector3(-24,5,39),new Vector3(6,3,49),new Vector3(4,-3,-88),new Vector3(8,-24,125)};
            var targets=new[]{new Vector3(-19,3,48),new Vector3(11,1,56),new Vector3(8,-5,-84),new Vector3(6,-25,131)};
            var names=new[]{"pens","descent","forest","lower-bridge"};
            for(int i=0;i<positions.Length;i++)
            {
                var go=new GameObject("Temporary fence review camera");var cam=go.AddComponent<Camera>();
                cam.enabled=false;cam.transform.position=positions[i];cam.transform.LookAt(targets[i]);cam.fieldOfView=65;cam.nearClipPlane=.08f;cam.farClipPlane=300;
                cam.clearFlags=CameraClearFlags.Skybox;
                var rt=new RenderTexture(1280,720,24);var old=RenderTexture.active;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
                try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(Out+"/installed-"+names[i]+".png",tex.EncodeToPNG());}
                finally{cam.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);}
            }
        }
        static void Capture(GameObject subject,Scene scene,string path)
        {
            var camGO=new GameObject("Preview camera");SceneManager.MoveGameObjectToScene(camGO,scene);var cam=camGO.AddComponent<Camera>();cam.scene=scene;
            cam.transform.position=new Vector3(5,3.4f,-9);cam.transform.LookAt(new Vector3(4.8f,.7f,0));cam.orthographic=true;cam.orthographicSize=3.3f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.12f,.13f,.15f);
            var lightGO=new GameObject("Preview light");SceneManager.MoveGameObjectToScene(lightGO,scene);var light=lightGO.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;light.transform.rotation=Quaternion.Euler(40,-30,0);
            var rt=new RenderTexture(1400,700,24);var previous=RenderTexture.active;var tex=new Texture2D(1400,700,TextureFormat.RGB24,false);
            try {cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1400,700),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}
            finally{cam.targetTexture=null;RenderTexture.active=previous;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
