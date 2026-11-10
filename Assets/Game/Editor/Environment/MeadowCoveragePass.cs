using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class MeadowCoveragePass
    {
        const int CandidateBudget=100000;
        const float Grid=.82f;
        const string Output="output/meadow-coverage";
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor" || EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open FranksConveyor in Edit Mode.");
            var roots=scene.GetRootGameObjects();
            var layer=roots.SelectMany(r=>r.GetComponentsInChildren<MeadowRouteExclusion>()).Single();
            var ground=layer.Ground.GetComponent<MeshCollider>();
            var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>()).Where(r=>r.enabled).ToArray();
            var decorations=renderers.Where(r=>IsGrass(r) && !r.transform.IsChildOf(layer.transform)
                && !r.GetComponentInParent<DarkFantasy.Items.HeldItem>()).ToArray();
            var reserved=renderers.Where(r=>r.name.StartsWith("Reused garden bed") || r.name.Contains("paving",StringComparison.OrdinalIgnoreCase)
                || r.name.Contains("paved base",StringComparison.OrdinalIgnoreCase) || r.name.StartsWith("Stone threshold")).Select(r=>r.bounds).ToArray();
            var occupied=new Dictionary<Vector2Int,List<Vector3>>();
            Vector2Int Cell(Vector3 p)=>new(Mathf.FloorToInt(p.x/Grid),Mathf.FloorToInt(p.z/Grid));
            foreach(var chunk in layer.Chunks)
            {
                var v=chunk.source.vertices;
                for(int i=0;i<v.Length;i+=8)
                {
                    var p=chunk.target.transform.TransformPoint((v[i]+v[i+1])*.5f);var cell=Cell(p);
                    if(!occupied.TryGetValue(cell,out var list))occupied[cell]=list=new List<Vector3>();
                    list.Add(p);
                }
            }
            int oldCount=layer.Chunks.Sum(c=>(int)c.source.GetIndexCount(0)/3);
            int allowance=Math.Max(0,(CandidateBudget-oldCount)/4);
            var choices=new List<(Vector3 p,int neighbours,double order)>();
            var rng=new System.Random(19228);var b=ground.bounds;
            int topTriangles=(int)ground.sharedMesh.GetIndexCount(0)/3;
            Physics.SyncTransforms();
            for(float x=b.min.x;x<b.max.x;x+=Grid)
            for(float z=b.min.z;z<b.max.z;z+=Grid)
            {
                var p=new Vector3(x+(.15f+(float)rng.NextDouble()*.7f)*Grid,b.max.y+1,z+(.15f+(float)rng.NextDouble()*.7f)*Grid);
                var ray=new Ray(p,Vector3.down);
                if(!ground.Raycast(ray,out var hit,b.size.y+2)||hit.triangleIndex>=topTriangles||hit.normal.y<.72f||hit.point.y< -10)continue;
                p=hit.point;
                var cell=Cell(p);int neighbours=0;bool close=false;
                for(int dx=-2;dx<=2;dx++)
                for(int dz=-2;dz<=2;dz++)
                    if(occupied.TryGetValue(cell+new Vector2Int(dx,dz),out var list))
                        foreach(var q in list)
                        {
                            float d=(new Vector2(p.x-q.x,p.z-q.z)).sqrMagnitude;
                            if(d<.58f*.58f)close=true;
                            if(d<1.7f*1.7f)neighbours++;
                        }
                if(close || reserved.Any(r=>p.x>=r.min.x-.18f&&p.x<=r.max.x+.18f&&p.z>=r.min.z-.18f&&p.z<=r.max.z+.18f&&Mathf.Abs(p.y-r.min.y)<1.6f))continue;
                if(Physics.RaycastAll(ray,b.size.y+2,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider!=ground&&h.point.y>p.y+.025f&&h.point.y<p.y+9&&!(h.collider is CharacterController)))continue;
                choices.Add((p+Vector3.up*.006f,neighbours,rng.NextDouble()));
            }

            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the working scene.");
            Directory.CreateDirectory(Output);
            Capture("before");
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            File.Copy(scene.path,Output+"/Before-"+stamp+".unity");
            var previous=layer.Decorations.Where(d=>d.target).ToDictionary(d=>d.target);
            foreach(var r in decorations)if(!previous.ContainsKey(r))previous.Add(r,new MeadowRouteExclusion.Decoration{target=r,originallyEnabled=true});
            var additions=choices.OrderBy(p=>p.neighbours).ThenBy(p=>p.order).Take(allowance).Select(p=>p.p).ToArray();
            var material=layer.Chunks[0].target.GetComponent<MeshRenderer>().sharedMaterial;
            var chunks=layer.Chunks.ToList();
            const string assets="Assets/Game/Art/MeadowPathSources";
            string folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(assets,"Coverage_"+stamp));
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Fill gaps in the meadow");
            AssetDatabase.StartAssetEditing();
            try
            {
                int i=0;
                foreach(var tile in additions.GroupBy(p=>new Vector2Int(Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24))))
                {
                    var go=new GameObject("Meadow chunk | gap fill "+tile.Key.x+","+tile.Key.y,typeof(MeshFilter),typeof(MeshRenderer));
                    Undo.RegisterCreatedObjectUndo(go,"Add grass coverage chunk");Undo.SetTransformParent(go.transform,layer.transform,"Group grass coverage");
                    var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;
                    var source=MeadowCardPass.Cards(go.transform,tile.ToList(),new System.Random(9027+i));
                    var filtered=UnityEngine.Object.Instantiate(source);
                    AssetDatabase.CreateAsset(source,folder+"/Source_"+i+".asset");AssetDatabase.CreateAsset(filtered,folder+"/Visible_"+i+".asset");i++;
                    var target=go.GetComponent<MeshFilter>();target.sharedMesh=filtered;
                    chunks.Add(new MeadowRouteExclusion.Chunk{source=source,filtered=filtered,target=target});
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
            Undo.RecordObject(layer,"Set meadow sources and path exclusions");
            layer.Configure(layer.Ground,chunks.ToArray());layer.SetDecorations(previous.Values.ToArray());EditorUtility.SetDirty(layer);
            MeadowRouteExclusionBuilder.Rebuild(scene);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            Capture("after");
            File.WriteAllText(Output+"/result.txt",$"Added candidates={additions.Length}\nChunks={chunks.Count}\nCandidate triangles={chunks.Sum(c=>(long)c.source.GetIndexCount(0)/3)}\nVisible triangles={chunks.Sum(c=>(long)c.filtered.GetIndexCount(0)/3)}\nDecorations linked={previous.Count}\nDecorations excluded={previous.Values.Count(d=>!d.target.enabled)}\n");
        }

        public static void Consolidate()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor" || scene.isDirty || EditorApplication.isPlaying)
                throw new InvalidOperationException("Saved FranksConveyor in Edit Mode required.");
            var layer=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MeadowRouteExclusion>()).Single();
            bool IsFill(MeadowRouteExclusion.Chunk chunk)=>chunk.target.name.StartsWith("Meadow chunk | gap fill ");
            var keep=layer.Chunks.Where(c=>!IsFill(c)).ToList();
            var groups=layer.Chunks.Where(IsFill).GroupBy(c=>
            {
                var p=c.target.transform.TransformPoint(c.source.bounds.center);
                return new Vector2Int(Mathf.FloorToInt(p.x/24),Mathf.FloorToInt(p.z/24));
            }).ToArray();
            int before=layer.Chunks.Length;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Group meadow gap tiles");
            foreach(var tile in groups)
            {
                var first=tile.First();keep.Add(first);
                if(tile.Count()==1)continue;
                var combined=new Mesh{indexFormat=IndexFormat.UInt32,name=first.source.name};
                combined.CombineMeshes(tile.Select(c=>new CombineInstance{mesh=c.source,
                    transform=first.target.transform.worldToLocalMatrix*c.target.transform.localToWorldMatrix}).ToArray(),true,true);
                combined.RecalculateBounds();var bounds=combined.bounds;bounds.Expand(.6f);combined.bounds=bounds;
                Undo.RegisterCompleteObjectUndo(first.source,"Group meadow candidate meshes");
                EditorUtility.CopySerialized(combined,first.source);EditorUtility.SetDirty(first.source);
                UnityEngine.Object.DestroyImmediate(combined);
                foreach(var redundant in tile.Skip(1))Undo.DestroyObjectImmediate(redundant.target.gameObject);
            }
            Undo.RecordObject(layer,"Group meadow chunks");
            layer.Configure(layer.Ground,keep.ToArray());EditorUtility.SetDirty(layer);
            MeadowRouteExclusionBuilder.Rebuild(scene);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
            File.AppendAllText(Output+"/result.txt",$"Consolidated chunks={before}->{keep.Count}\nFinal triangles={keep.Sum(c=>(long)c.filtered.GetIndexCount(0)/3)}\n");
        }

        static void Capture(string label)
        {
            var source=SceneView.lastActiveSceneView?.camera;
            if(!source)return;
            var go=new GameObject("Meadow coverage check");
            var camera=go.AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            camera.cameraType=CameraType.Game;
            var rt=new RenderTexture(1200,750,24);
            var image=new Texture2D(1200,750,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            try
            {
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,1200,750),0,0);image.Apply();
                File.WriteAllBytes(Output+"/"+label+".png",image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous;camera.targetTexture=null;
                UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
            }
        }

        static bool IsGrass(Renderer r) => r.name.StartsWith("Grass_",StringComparison.OrdinalIgnoreCase)
            || r.name.StartsWith("Arrival verge tuft ",StringComparison.Ordinal);
    }
}
