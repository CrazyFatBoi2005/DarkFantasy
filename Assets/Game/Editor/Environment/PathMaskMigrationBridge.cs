using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using DarkFantasy.Paths;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class PathMaskMigrationBridge
    {
        const string Output="output/path-mask";
        static double next;
        static PathMaskMigrationBridge(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;
            string request=Output+"/request.txt";if(!File.Exists(request))return;
            string action=File.ReadAllText(request).Trim();File.Delete(request);
            try{if(action=="apply")Apply();else if(action=="inspect")Inspect();else if(action=="grass-gaps")GrassGapsAudit();else if(action=="fill-grass-gaps")MeadowCoveragePass.Apply();else if(action=="group-grass-gaps")MeadowCoveragePass.Consolidate();else if(action=="meadow-paths")MeadowRouteExclusionBuilder.Install();else if(action=="meadow-cards")MeadowCardPass.Apply();else if(action=="meadow-audit")MeadowAudit();else if(action=="cleanup-retired")CleanupRetired();else if(action=="rebake")Rebake();else throw new Exception("Unknown action");File.WriteAllText(Output+"/result.txt",DateTime.UtcNow.ToString("O")+" "+action+" OK");}
            catch(Exception e){File.WriteAllText(Output+"/result.txt",e.ToString());Debug.LogException(e);}
        }
        static WaypointPath[] Paths()=>SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WaypointPath>(true)).ToArray();
        static string Hierarchy(Transform t) => t.parent ? Hierarchy(t.parent)+"/"+t.name : t.name;
        static void MeadowAudit()
        {
            var lines=Paths().Select(p=>"PATH "+Hierarchy(p.transform)).ToList();
            var all=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true));
            foreach(var t in all.Where(t=>t.name=="Ground cover | continuous meadow"))
            {
                var meshes=t.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.sharedMesh).ToArray();
                long Triangles(MeshFilter m) => Enumerable.Range(0,m.sharedMesh.subMeshCount)
                    .Where(i=>m.sharedMesh.GetTopology(i)==MeshTopology.Triangles).Sum(i=>(long)m.sharedMesh.GetIndexCount(i)/3);
                var enabled=meshes.Where(m=>m.gameObject.activeInHierarchy && m.TryGetComponent<MeshRenderer>(out var r) && r.enabled).ToArray();
                lines.Add($"MEADOW {Hierarchy(t)} meshes={meshes.Length} total={meshes.Sum(Triangles)} enabled={enabled.Length} enabledTriangles={enabled.Sum(Triangles)}");
            }
            foreach(var t in all.Where(t=>t.name=="Forest cliff | scoped coastline"))
            {
                var renderers=t.GetComponentsInChildren<Renderer>(true);
                var colliders=t.GetComponentsInChildren<Collider>(true);
                lines.Add($"CLIFF {Hierarchy(t)} active={t.gameObject.activeInHierarchy} renderers={renderers.Count(r=>r.enabled&&r.gameObject.activeInHierarchy)}/{renderers.Length} colliders={colliders.Count(c=>c.enabled&&c.gameObject.activeInHierarchy)}/{colliders.Length}");
                lines.AddRange(renderers.Where(r=>r.enabled&&r.gameObject.activeInHierarchy).Select(r=>"VISIBLE "+r.name).Distinct());
                lines.AddRange(colliders.Where(c=>c.enabled&&c.gameObject.activeInHierarchy).Select(c=>"COLLIDER "+c.name).Distinct());
            }
            File.WriteAllLines(Output+"/meadow-audit.txt",lines);
        }
        static void CleanupRetired()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor" || scene.isDirty)throw new Exception("Open the saved FranksConveyor scene first.");
            var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            var states=all.SelectMany(t=>t.GetComponents<DarkFantasy.FranksConveyor.OvernightEnvironmentState>()).ToArray();
            string[] fields={"poses","renderers","colliders"};
            var retired=new System.Collections.Generic.HashSet<Transform>();
            foreach(var state in states)
            {
                var so=new SerializedObject(state);
                foreach(var name in fields.Skip(1))
                {
                    var list=so.FindProperty(name);
                    for(int j=0;j<list.arraySize;j++)
                        if(list.GetArrayElementAtIndex(j).FindPropertyRelative("target").objectReferenceValue is Component c && c)
                            retired.Add(c.transform);
                }
            }
            foreach(var t in all.Where(t=>t.root.name=="Forest cliff | scoped coastline" && t!=t.root))retired.Add(t);
            bool IsInert(Transform t) => t.childCount==0 && !PrefabUtility.IsPartOfPrefabInstance(t) &&
                t.GetComponents<Component>().All(c=>c && (c is Transform || c is MeshFilter ||
                    (c is MeshRenderer r && !r.enabled) || (c is Collider collider && !collider.enabled))) &&
                (t.GetComponent<MeshRenderer>() || t.GetComponent<Collider>());
            var candidates=retired.Where(IsInert).ToHashSet();
            var kept=new System.Collections.Generic.List<string>();
            foreach(var owner in all.SelectMany(t=>t.GetComponents<Component>()))
            {
                if(!owner || owner is Transform || owner is DarkFantasy.FranksConveyor.OvernightEnvironmentState)continue;
                var it=new SerializedObject(owner).GetIterator();
                while(it.Next(true))
                {
                    if(it.propertyType!=SerializedPropertyType.ObjectReference)continue;
                    Transform target=null;
                    if(it.objectReferenceValue is Component c && c)target=c.transform;
                    if(it.objectReferenceValue is GameObject g && g)target=g.transform;
                    if(target && target!=owner.transform && candidates.Remove(target))
                        kept.Add(Hierarchy(target)+" referenced by "+Hierarchy(owner.transform)+"."+it.propertyPath);
                }
            }
            string backup=Output+"/backup/FranksConveyor-before-legacy-cleanup-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity";
            Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(scene.path,backup);
            var removed=candidates.Select(Hierarchy).OrderBy(n=>n).ToArray();
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Remove retired scenery");
            foreach(var state in states)
            {
                var so=new SerializedObject(state);
                foreach(var name in fields)
                {
                    var list=so.FindProperty(name);
                    for(int j=list.arraySize-1;j>=0;j--)
                        if(list.GetArrayElementAtIndex(j).FindPropertyRelative("target").objectReferenceValue is Component c && c && candidates.Contains(c.transform))
                            list.DeleteArrayElementAtIndex(j);
                }
                so.ApplyModifiedProperties();
            }
            foreach(var t in candidates)Undo.DestroyObjectImmediate(t.gameObject);
            DarkFantasy.EditorTests.WaypointPathPersistenceVerifier.Verify();
            Undo.CollapseUndoOperations(group);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Scene could not be saved.");
            File.WriteAllLines(Output+"/legacy-cleanup.txt",new[]{"Backup "+backup,"Removed "+removed.Length,"Kept referenced "+kept.Count}.Concat(removed).Concat(kept));
        }
        static void GrassGapsAudit()
        {
            var all=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true));
            var mask=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<GroundPathMask>();
            File.WriteAllLines(Output+"/grass-gaps.txt",all.Where(r=>r.enabled&&r.gameObject.activeInHierarchy
                && !r.name.StartsWith("Meadow chunk") && (r.name.ToLower().Contains("grass")||r.name.ToLower().Contains("tuft")||r.name.ToLower().Contains("reed")))
                .Select(r=>Hierarchy(r.transform)+" | "+r.bounds.center+" | covered="+MeadowRouteExclusionBuilder.Covered(mask,r.bounds.center)+" | "+string.Join(",",r.sharedMaterials.Select(m=>m?m.name:"null"))));
        }
        static void Inspect()
        {
            var lines=Paths().Select(p=>p.name+" active="+p.isActiveAndEnabled+" points="+p.Points.Count+" width="+p.Width+" smoothness="+p.Smoothness+" triangles="+(p.GetComponent<MeshFilter>()&&p.GetComponent<MeshFilter>().sharedMesh?p.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3:0)+" grounds="+string.Join(",",p.GroundColliders.Select(g=>g?g.name:"null")));
            File.WriteAllLines(Output+"/routes.txt",lines);
        }
        static void Rebake()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor")throw new Exception("Expected FranksConveyor scene");
            if(!WaypointPathMaskBaker.Bake(scene,out var message))throw new Exception(message);
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.OpenScene(scene.path);
            DarkFantasy.EditorTests.WaypointPathPersistenceVerifier.Verify();
            Inspect();
        }
        static void Apply()
        {
            var scene=SceneManager.GetActiveScene();if(scene.name!="FranksConveyor")throw new Exception("Expected FranksConveyor scene");
            EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory(Output+"/backup");File.Copy(scene.path,Output+"/backup/FranksConveyor.unity",true);
            var paths=Paths().Where(p=>p.isActiveAndEnabled).ToArray();if(paths.Length==0)throw new Exception("No active paths");
            var groundMeshes=paths.SelectMany(p=>p.GroundColliders).OfType<MeshCollider>().Where(c=>c.sharedMesh).Distinct().ToDictionary(c=>c,c=>(mesh:c.sharedMesh,vertices:c.sharedMesh.vertexCount,indices:c.sharedMesh.triangles.Length));
            long before=paths.Sum(p=>(long)(p.GetComponent<MeshFilter>()&&p.GetComponent<MeshFilter>().sharedMesh?p.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3:0));
            if(!WaypointPathEditor.BuildAndSave(paths[0],"",out var message))throw new Exception(message);
            foreach(var item in groundMeshes)
                if(item.Key.sharedMesh!=item.Value.mesh || item.Key.sharedMesh.vertexCount!=item.Value.vertices || item.Key.sharedMesh.triangles.Length!=item.Value.indices)throw new Exception("Ground topology was changed unexpectedly");
            long after=paths.Sum(p=>(long)(p.GetComponent<MeshFilter>()&&p.GetComponent<MeshFilter>().sharedMesh?p.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3:0));
            int drawing=paths.Count(p=>p.GetComponent<Renderer>()&&p.GetComponent<Renderer>().enabled&&p.GetComponent<MeshFilter>()&&p.GetComponent<MeshFilter>().sharedMesh);
            File.WriteAllText(Output+"/migration.txt",$"Routes={paths.Length}\nPath triangles before={before}\nPath triangles after={after}\nDrawing path meshes={drawing}\nGround topology unchanged={groundMeshes.Count}\n{message}\n");
            if(after!=0||drawing!=0)throw new Exception("Some route meshes remain; inspect migration report");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Inspect();
        }
    }
}
