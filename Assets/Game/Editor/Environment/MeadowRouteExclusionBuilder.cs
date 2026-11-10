using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Paths;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class MeadowRouteExclusionBuilder
    {
        public static bool Covered(GroundPathMask mask,Vector3 world)
        {
            if(!mask || !mask.isActiveAndEnabled || !mask.Mask)return false;
            var b=mask.WorldBounds;
            float x=(world.x-b.x)/b.z,z=(world.z-b.y)/b.w;
            return x>=0&&x<=1&&z>=0&&z<=1 && mask.Mask.GetPixelBilinear(x,z).a>.15f;
        }
        public static int[] Filter(Mesh mesh,Matrix4x4 localToWorld,Func<Vector3,bool> covered)
        {
            var v=mesh.vertices;
            if(v.Length%8!=0)throw new InvalidOperationException("Expected crossed tuft cards, eight vertices per tuft.");
            var keep=new HashSet<int>();
            for(int i=0;i<v.Length;i+=8)
            {
                // Test both card bases and their centre so grass does not overhang the road.
                bool blocked=false;
                for(int card=0;card<2&&!blocked;card++)
                {
                    var a=localToWorld.MultiplyPoint3x4(v[i+card*4]);
                    var b=localToWorld.MultiplyPoint3x4(v[i+card*4+1]);
                    int steps=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.12f));
                    for(int j=0;j<=steps&&!blocked;j++)blocked=covered(Vector3.Lerp(a,b,j/(float)steps));
                }
                if(blocked)continue;
                for(int j=0;j<8;j++)keep.Add(i+j);
            }
            var input=mesh.triangles;var result=new List<int>();
            for(int i=0;i<input.Length;i+=3)
                if(keep.Contains(input[i])&&keep.Contains(input[i+1])&&keep.Contains(input[i+2]))
                    result.AddRange(new[]{input[i],input[i+1],input[i+2]});
            return result.ToArray();
        }
        public static void Rebuild(Scene scene)
        {
            foreach(var layer in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MeadowRouteExclusion>(true)))
            {
                if(!layer.Ground || !layer.Ground.Mask || !layer.Ground.Mask.isReadable)
                    throw new InvalidOperationException("Meadow needs a readable ground route mask: "+layer.name);
                foreach(var item in layer.Decorations)
                {
                    if(!item.target)continue;
                    var b=item.target.bounds;
                    bool blocked=Covered(layer.Ground,b.center) || new[]{new Vector3(b.min.x,b.min.y,b.min.z),new Vector3(b.max.x,b.min.y,b.max.z),new Vector3(b.min.x,b.min.y,b.max.z),new Vector3(b.max.x,b.min.y,b.min.z)}.Any(p=>Covered(layer.Ground,p));
                    Undo.RecordObject(item.target,"Exclude grass decoration from roads");
                    item.target.enabled=item.originallyEnabled&&!blocked;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item.target);
                }
                foreach(var chunk in layer.Chunks)
                {
                    if(!chunk.target||!chunk.source||!chunk.filtered)throw new InvalidOperationException("Missing meadow source or result.");
                    Undo.RegisterCompleteObjectUndo(chunk.filtered,"Rebuild grass around paths");
                    EditorUtility.CopySerialized(chunk.source,chunk.filtered);
                    chunk.filtered.triangles=Filter(chunk.source,chunk.target.transform.localToWorldMatrix,p=>Covered(layer.Ground,p));
                    EditorUtility.SetDirty(chunk.filtered);
                    Undo.RecordObject(chunk.target,"Assign road-filtered grass");
                    chunk.target.sharedMesh=chunk.filtered;
                }
            }
        }

        public static void Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor" || EditorApplication.isPlaying)throw new InvalidOperationException("Edit-mode farm required.");
            EditorSceneManager.SaveScene(scene);
            System.IO.Directory.CreateDirectory("output/meadow-paths");
            System.IO.File.Copy(scene.path,"output/meadow-paths/Before.unity",true);
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
            var meadow=all.Single(t=>t.name=="Ground cover | continuous meadow");
            if(meadow.GetComponent<MeadowRouteExclusion>())throw new InvalidOperationException("Already installed.");
            var ground=all.Single(t=>t.name=="Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var mask=ground.GetComponent<GroundPathMask>();
            var chunks=meadow.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh).ToArray();
            var folder="Assets/Game/Art/MeadowPathSources";
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Game/Art","MeadowPathSources");
            var records=new List<MeadowRouteExclusion.Chunk>();
            int additions=0;
            AssetDatabase.StartAssetEditing();
            try
            {
                for(int i=0;i<chunks.Length;i++)
                {
                    var target=chunks[i];
                    var source=UnityEngine.Object.Instantiate(target.sharedMesh);
                    source.name="Meadow candidates "+i;
                    var vertices=source.vertices; var bounds=target.GetComponent<Renderer>().bounds;
                    // Add potential roots under today's roads, so moving a road restores vegetation.
                    // Roots are partitioned by chunk bounds and a global grid to avoid repeats.
                    var extra=new List<Vector3>();
                    for(float x=Mathf.Ceil(bounds.min.x/.68f)*.68f;x<bounds.max.x;x+=.68f)
                    for(float z=Mathf.Ceil(bounds.min.z/.68f)*.68f;z<bounds.max.z;z+=.68f)
                    {
                        var ray=new Ray(new Vector3(x,80,z),Vector3.down);
                        if(!ground.Raycast(ray,out var hit,150)||hit.normal.y<.87f||!Covered(mask,hit.point))continue;
                        if(!claimed.Add(new Vector2Int(Mathf.RoundToInt(x/.68f),Mathf.RoundToInt(z/.68f))))continue;
                        if(Physics.RaycastAll(ray,150,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider!=ground&&h.point.y>hit.point.y+.1f&&h.point.y<hit.point.y+3&&!(h.collider is CharacterController)))continue;
                        extra.Add(hit.point+Vector3.up*.006f);
                    }
                    if(extra.Count>0)
                    {
                        var added=MeadowCardPass.Cards(target.transform,extra,new System.Random(8100+i));
                        var combined=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                        combined.CombineMeshes(new[]{new CombineInstance{mesh=source,transform=Matrix4x4.identity},new CombineInstance{mesh=added,transform=Matrix4x4.identity}},true,true);
                        UnityEngine.Object.DestroyImmediate(source);UnityEngine.Object.DestroyImmediate(added);
                        source=combined;source.name="Meadow candidates "+i;additions+=extra.Count;
                    }
                    AssetDatabase.CreateAsset(source,folder+"/Source_"+i+".asset");
                    var filtered=UnityEngine.Object.Instantiate(source);
                    AssetDatabase.CreateAsset(filtered,folder+"/Visible_"+i+".asset");
                    records.Add(new MeadowRouteExclusion.Chunk{target=target,source=source,filtered=filtered});
                }
            }
            finally{AssetDatabase.StopAssetEditing();claimed.Clear();}
            var layer=Undo.AddComponent<MeadowRouteExclusion>(meadow.gameObject);
            layer.Configure(mask,records.ToArray());EditorUtility.SetDirty(layer);
            Rebuild(scene);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            System.IO.File.WriteAllText("output/meadow-paths/install.txt",$"Chunks={records.Count}\nAdditional candidate tufts under roads={additions}\nVisible triangles={records.Sum(c=>(long)c.filtered.triangles.Length/3)}\nCandidate triangles={records.Sum(c=>(long)c.source.triangles.Length/3)}\n");
        }
        static readonly HashSet<Vector2Int> claimed=new();
    }
}
