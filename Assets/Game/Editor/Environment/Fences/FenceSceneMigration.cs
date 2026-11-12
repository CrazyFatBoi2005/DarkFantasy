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
    public static class FenceSceneMigration
    {
        const string Out="output/farm-fences";
        const string RootName="Farm fences | authored routes";
        static readonly HashSet<string> Rails=new HashSet<string>{"Fence rail","Pen side","Tether rail","Cliff guard rail","Weathered cliff rail","Old bridge upper rail","Winding handrail","Open farm rail"};
        static readonly HashSet<string> Retired=new HashSet<string>{"Fence post","Fence rail","Pen side","Tether rail","Tether post -6","Tether post -4","Cliff guard rail","Cliff lower rail","Cliff guard post","Weathered cliff rail","Cliff post","Old bridge upper rail","Old bridge lower rail","Grounded winding rail post","Winding handrail","Open farm rail","Weathered pen post","Weathered fence post","Open pen rail","Oak rail post","Oak handrail"};
        sealed class Edge { public Vector3 a,b; public string zone; }
        static Transform[] All()=>SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
        static bool Wood(Transform t)=>t.GetComponent<Renderer>() && t.GetComponent<Renderer>().sharedMaterials.Any(m=>m && m.name=="Old_oak");
        static float XZ(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        static bool Active(Transform t)=>t.gameObject.activeInHierarchy && t.GetComponent<Renderer>() && t.GetComponent<Renderer>().enabled;
        static bool Floor(Collider ground,Vector3 p,out Vector3 hit)
        { if(ground.Raycast(new Ray(p+Vector3.up*30,Vector3.down),out var h,120)){hit=h.point;return true;}hit=p;return false; }
        static List<List<Vector3>> Plan(out Transform[] old,out Collider ground)
        {
            var all=All();ground=all.Single(t=>t.name=="Relief | Continuous authoritative terrain").GetComponent<Collider>();
            old=all.Where(t=>Retired.Contains(t.name)&&Wood(t)).ToArray();
            var edges=new List<Edge>();
            foreach(var t in old.Where(t=>Rails.Contains(t.name)&&Active(t)))
            {
                var mf=t.GetComponent<MeshFilter>();if(!mf || !mf.sharedMesh)throw new Exception("No source mesh "+t.name);
                var bounds=mf.sharedMesh.bounds;var size=Vector3.Scale(bounds.size,t.lossyScale);
                int axis=size.x>=size.y&&size.x>=size.z?0:size.y>=size.z?1:2;
                var off=Vector3.zero;off[axis]=bounds.extents[axis];
                var a=t.TransformPoint(bounds.center-off);var b=t.TransformPoint(bounds.center+off);
                string zone=t.parent.name;
                if(edges.Any(e=>e.zone==zone && ((XZ(e.a,a)<.15f&&XZ(e.b,b)<.15f)||(XZ(e.a,b)<.15f&&XZ(e.b,a)<.15f))))continue;
                if(a.y>-15)
                {
                    if(!Floor(ground,a,out a)||!Floor(ground,b,out b))throw new Exception("No terrain under "+t.name+" "+t.position);
                }
                else {a.y-=.9f;b.y-=.9f;}
                if(XZ(a,b)<.15f)throw new Exception("Vertical rail extraction "+t.name);
                edges.Add(new Edge{a=a,b=b,zone=zone});
            }
            var routes=new List<List<Vector3>>();
            while(edges.Count>0)
            {
                var first=edges[0];edges.RemoveAt(0);var points=new List<Vector3>{first.a,first.b};
                bool extended=true;
                while(extended)
                {
                    extended=false;
                    for(int i=0;i<edges.Count;i++)
                    {
                        var e=edges[i];if(e.zone!=first.zone)continue;
                        if(Vector3.Distance(points[points.Count-1],e.a)<.16f){points.Add(e.b);}
                        else if(Vector3.Distance(points[points.Count-1],e.b)<.16f){points.Add(e.a);}
                        else if(Vector3.Distance(points[0],e.b)<.16f){points.Insert(0,e.a);}
                        else if(Vector3.Distance(points[0],e.a)<.16f){points.Insert(0,e.b);}
                        else continue;
                        edges.RemoveAt(i);extended=true;break;
                    }
                }
                routes.Add(points);
            }
            // Add control points at changes in terrain grade instead of relaxing the no-floating tolerance.
            for(int i=0;i<routes.Count;i++)
            {
                if(routes[i][0].y < -15)continue;
                var refined=new List<Vector3>{routes[i][0]};
                for(int j=1;j<routes[i].Count;j++)Refine(ground,routes[i][j-1],routes[i][j],refined,0);
                routes[i]=refined;
            }
            return routes;
        }
        static void Refine(Collider ground,Vector3 a,Vector3 b,List<Vector3> output,int depth)
        {
            bool split=false;
            for(int k=1;k<4;k++){var p=Vector3.Lerp(a,b,k/4f);if(!Floor(ground,p,out var actual))throw new Exception("Missing terrain");if(Mathf.Abs(actual.y-p.y)>.12f)split=true;}
            if(split && depth<8 && XZ(a,b)>.4f)
            {
                Floor(ground,(a+b)*.5f,out var mid);Refine(ground,a,mid,output,depth+1);Refine(ground,mid,b,output,depth+1);
            }
            else output.Add(b);
        }
        public static void RequireLegacyScene()
        {
            if(All().Any(t=>t.name==RootName))throw new InvalidOperationException("Legacy scene pass retired: edit FenceRoute instances instead. This pass would restore primitive fences.");
        }
        public static void Audit()
        {
            var routes=Plan(out var old,out var ground);
            File.WriteAllLines(Out+"/migration-plan.txt",new[]{"old="+old.Length+" routes="+routes.Count}.Concat(routes.Select((p,i)=>i+": "+string.Join(" -> ",p.Select(v=>v.ToString("F2"))))));
        }
        public static void Validate()
        {
            var all=All();var routes=all.Select(t=>t.GetComponent<FenceRoute>()).Where(r=>r).ToArray();
            if(routes.Length==0)throw new Exception("No routes");
            int sections=0;
            foreach(var route in routes)
            {
                var members=route.Generated.GetComponentsInChildren<FenceSection>();
                for(int i=0;i<members.Length;i++)
                {
                    if(i>0 && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(members[i].gameObject)==PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(members[i-1].gameObject))throw new Exception("Repeated neighbors");
                    if(i>0)for(int r=0;r<3;r++)
                        if(Vector3.Distance(members[i-1].Rails[r].TransformPoint(Vector3.right*route.Bank.NativeLength),members[i].Rails[r].position)>.002f)throw new Exception("Disconnected rails "+route.name);
                }
                sections+=members.Length;
            }
            var legacy=all.Where(t=>Retired.Contains(t.name)&&Wood(t)).ToArray();
            if(legacy.Length>0)throw new Exception("Remaining legacy objects: "+legacy.Length);
            File.WriteAllText(Out+"/validation.txt",$"PASS {routes.Length} routes, {sections} sections; no adjacent repeats, rail joins <2mm, no legacy wood fence objects.");
        }
        public static void CleanLegacyColliders()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor" || EditorApplication.isPlaying || !All().Any(t=>t.name==RootName))throw new Exception("Migrated edit-mode farm required");
            var old=All().Where(t=>t.name=="Visible rail boundary collider").ToArray();
            var objects=new HashSet<UnityEngine.Object>(old.SelectMany(t=>t.GetComponents<Component>()).Cast<UnityEngine.Object>().Concat(old.Select(t=>(UnityEngine.Object)t.gameObject)));
            foreach(var mb in All().SelectMany(t=>t.GetComponents<MonoBehaviour>()).Where(m=>m))
            {
                if(mb is DarkFantasy.FranksConveyor.OvernightEnvironmentState)continue;
                var so=new SerializedObject(mb);var it=so.GetIterator();
                while(it.Next(true))if(it.propertyType==SerializedPropertyType.ObjectReference && it.objectReferenceValue && objects.Contains(it.objectReferenceValue))throw new Exception("Boundary still referenced by "+mb.name+"."+it.propertyPath);
            }
            foreach(var state in All().SelectMany(t=>t.GetComponents<DarkFantasy.FranksConveyor.OvernightEnvironmentState>()))
            {
                Undo.RecordObject(state,"Prune retired fence collider snapshots");var so=new SerializedObject(state);
                foreach(string field in new[]{"poses","renderers","colliders"})
                {
                    var list=so.FindProperty(field);
                    for(int i=list.arraySize-1;i>=0;i--)
                        if(objects.Contains(list.GetArrayElementAtIndex(i).FindPropertyRelative("target").objectReferenceValue))list.DeleteArrayElementAtIndex(i);
                }
                so.ApplyModifiedProperties();
            }
            foreach(var t in old)Undo.DestroyObjectImmediate(t.gameObject);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Out+"/cleanup.txt","Removed obsolete fence boundary colliders: "+old.Length);
        }
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();if(scene.name!="FranksConveyor"||scene.isDirty||EditorApplication.isPlaying)throw new Exception("Saved edit-mode farm required.");
            if(All().Any(t=>t.name==RootName))throw new Exception("Already migrated. Edit existing routes.");
            var paths=Plan(out var old,out var ground);var oldObjects=new HashSet<UnityEngine.Object>(old.SelectMany(t=>t.GetComponents<Component>()).Cast<UnityEngine.Object>().Concat(old.Select(t=>(UnityEngine.Object)t.gameObject)));
            foreach(var mb in All().SelectMany(t=>t.GetComponents<MonoBehaviour>()).Where(m=>m && !old.Contains(m.transform)))
            {
                if(mb is DarkFantasy.FranksConveyor.OvernightEnvironmentState) continue;
                var so=new SerializedObject(mb);var it=so.GetIterator();
                while(it.Next(true))if(it.propertyType==SerializedPropertyType.ObjectReference && it.objectReferenceValue && oldObjects.Contains(it.objectReferenceValue))throw new Exception("External reference: "+mb.name+"."+it.propertyPath);
            }
            string backup="Assets/Game/Scenes/Backups/FranksConveyor_BeforeFenceMigration_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity";
            EditorSceneManager.SaveScene(scene,backup,true);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Migrate farm fences");
            try
            {
                var root=new GameObject(RootName);Undo.RegisterCreatedObjectUndo(root,"Migrate fences");
                var bank=AssetDatabase.LoadAssetAtPath<FenceBank>("Assets/Game/Art/FarmFences/FarmFenceBank.asset");
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmFences/FarmFenceRoute.prefab");
                for(int i=0;i<paths.Count;i++)
                {
                    var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);go.name="Fence route "+i.ToString("00");Undo.RegisterCreatedObjectUndo(go,"Migrate fences");
                    var route=go.GetComponent<FenceRoute>();
                    var oldPoints=route.Points.ToArray();var so=new SerializedObject(route);so.FindProperty("points").arraySize=paths[i].Count;
                    so.FindProperty("seed").intValue=910+i*17;so.FindProperty("snapToGround").boolValue=paths[i][0].y>-15;
                    so.FindProperty("ground").arraySize=1;so.FindProperty("ground").GetArrayElementAtIndex(0).objectReferenceValue=ground;
                    so.FindProperty("groundTolerance").floatValue=.25f;
                    so.FindProperty("maxSlope").floatValue=55f;
                    so.FindProperty("startPost").boolValue=!paths.Take(i).SelectMany(p=>p).Any(p=>Vector3.Distance(p,paths[i][0])<.16f);
                    so.FindProperty("endPost").boolValue=!paths.Take(i).SelectMany(p=>p).Any(p=>Vector3.Distance(p,paths[i][paths[i].Count-1])<.16f);
                    for(int j=0;j<paths[i].Count;j++){var point=new GameObject("Point "+j);point.transform.SetParent(go.transform,false);point.transform.position=paths[i][j];point.AddComponent<FencePoint>();Undo.RegisterCreatedObjectUndo(point,"Migrate fences");so.FindProperty("points").GetArrayElementAtIndex(j).objectReferenceValue=point.transform;}
                    so.ApplyModifiedProperties();foreach(var p in oldPoints)if(p)Undo.DestroyObjectImmediate(p.gameObject);
                    try {FenceRouteEditor.Build(route);} catch(Exception e){throw new Exception("Route "+i+": "+e.Message,e);}
                    PrefabUtility.RecordPrefabInstancePropertyModifications(route);
                }
                foreach(var state in All().SelectMany(t=>t.GetComponents<DarkFantasy.FranksConveyor.OvernightEnvironmentState>()))
                {
                    Undo.RecordObject(state,"Remove retired fence restoration entries");
                    var so=new SerializedObject(state);
                    foreach(string field in new[]{"poses","renderers","colliders"})
                    {
                        var list=so.FindProperty(field);
                        for(int i=list.arraySize-1;i>=0;i--)
                            if(oldObjects.Contains(list.GetArrayElementAtIndex(i).FindPropertyRelative("target").objectReferenceValue))list.DeleteArrayElementAtIndex(i);
                    }
                    so.ApplyModifiedProperties();
                }
                // Scene components have been reference-audited before removing old primitive geometry.
                foreach(var t in old)if(t)Undo.DestroyObjectImmediate(t.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Undo.CollapseUndoOperations(group);
                File.WriteAllText(Out+"/migration-result.txt",$"Saved {paths.Count} routes. Removed {old.Length} legacy wooden objects. Backup: {backup}");
            }catch{Undo.RevertAllDownToGroup(group);EditorSceneManager.SaveScene(scene);throw;}
        }
    }
}
