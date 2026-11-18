using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace DarkFantasy.EditorTools
{
    public static partial class FrankHousePrefabIntegration
    {
        [MenuItem("Dark Fantasy/House/Join stone perimeter to shared house")]
        public static void ExtendFence()
        {
            RequireSaved(FarmScene);
            if(GameObject.Find("House perimeter | joined stone returns"))throw new InvalidOperationException("Stone returns are already installed.");
            var house=SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g)==PrefabPath);
            var flank=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Single(t=>t.name=="Cliff wall | behind woodshed");
            var body=flank.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="High cliff masonry").OrderBy(r=>r.bounds.center.x).First();
            var cap=flank.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Rough stone cap").OrderBy(r=>Mathf.Abs(r.bounds.center.x-body.bounds.center.x)).First();
            var thorn=flank.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Dark thorn on perimeter").OrderBy(r=>Mathf.Abs(r.bounds.center.x-body.bounds.center.x)).First();
            var root=new GameObject("House perimeter | joined stone returns");Undo.RegisterCreatedObjectUndo(root,"Close house perimeter");
            var corner=house.transform.TransformPoint(new Vector3(9,0,4.88f));
            var a=new Vector3(11.9f,0,15.45f);var turn=new Vector3(a.x,0,-.45f);
            var end=new Vector3(corner.x-.10f,0,turn.z);
            int meshIndex=0;
            Join(a,turn);Join(turn,end);
            Physics.SyncTransforms();
            // A chest-height sweep must meet masonry all the way from the old end into the house corner.
            foreach(var ends in new[]{(a,turn),(turn,end)})
            for(float t=.02f;t<1;t+=.04f)
            {
                var p=Vector3.Lerp(ends.Item1,ends.Item2,t)+Vector3.up*7;
                var normal=Vector3.Cross((ends.Item2-ends.Item1).normalized,Vector3.up);
                if(!Physics.RaycastAll(p+normal*2,-normal,4,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(root.transform)))
                    throw new Exception("Stone return has a gap at "+p);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
            void Join(Vector3 from,Vector3 to)
            {
                int count=Mathf.CeilToInt(Vector3.Distance(from,to)/1.968f);
                var direction=(to-from).normalized;
                var rotation=Quaternion.Euler(0,-Mathf.Atan2(direction.z,direction.x)*Mathf.Rad2Deg,0);
                for(int i=0;i<count;i++)
                {
                    var centre=Vector3.Lerp(from,to,(i+.5f)/count);
                    float ratio=(Vector3.Distance(from,to)/count+.11f)/body.bounds.size.x;
                    foreach(var source in new[]{body,cap,thorn})
                    {
                        var g=new GameObject(source.name+" | house join");g.transform.SetParent(root.transform,false);g.isStatic=true;
                        var mesh=Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);var points=mesh.vertices;var normals=mesh.normals;
                        for(int j=0;j<points.Length;j++)
                        {
                            var p=source.transform.TransformPoint(points[j]);p.x=(p.x-body.bounds.center.x)*ratio;p.z-=body.bounds.center.z;
                            points[j]=centre+rotation*p;
                            if(normals.Length>0)normals[j]=rotation*source.transform.TransformDirection(normals[j]);
                        }
                        mesh.vertices=points;if(normals.Length>0)mesh.normals=normals;mesh.RecalculateBounds();
                        string path=Art+"/Meshes/PerimeterJoin"+(meshIndex==0?"":" "+meshIndex)+".asset";meshIndex++;
                        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if(saved){EditorUtility.CopySerialized(mesh,saved);Object.DestroyImmediate(mesh);mesh=saved;EditorUtility.SetDirty(saved);}
                        else AssetDatabase.CreateAsset(mesh,path);
                        g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterials=source.sharedMaterials;
                        if(source==body)g.AddComponent<MeshCollider>().sharedMesh=mesh;
                    }
                }
            }
        }
    }
}
