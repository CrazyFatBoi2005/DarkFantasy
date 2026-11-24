using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class WaypointPathMaskBaker
    {
        const string ShaderName = "DarkFantasy/Ground Road R1";
        const string AssetRoot = "Assets/Game/Art/PathMasks";

        sealed class Route
        {
            public List<(List<Vector3> curve, float halfWidth, float fade)> Arms;
            public HashSet<Vector3> Junctions;
            public float HalfWidth, Fade;
        }

        [MenuItem("Dark Fantasy/Environment/Rebuild Road Surface Masks")]
        static void BakeActive()
        {
            if (!Bake(SceneManager.GetActiveScene(), out var message)) Debug.LogWarning(message);
        }

        public static bool Bake(Scene scene, out string message)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || string.IsNullOrEmpty(scene.path))
            { message = "Save the scene and rebuild in Edit Mode."; return false; }

            var roots = scene.GetRootGameObjects();
            var allPaths = roots.SelectMany(r => r.GetComponentsInChildren<WaypointPath>(true)).ToArray();
            var receivers = new Dictionary<Renderer, List<Route>>();
            foreach (var binder in roots.SelectMany(r => r.GetComponentsInChildren<GroundPathMask>(true)))
                if (binder.TryGetComponent<Renderer>(out var renderer) && Supports(renderer))
                    receivers[renderer] = new List<Route>();

            var activePaths = allPaths.Where(path => path.isActiveAndEnabled).ToArray();
            foreach (var path in activePaths)
            {
                if (!float.IsFinite(path.Width) || path.Width <= 0 || !float.IsFinite(path.EdgeSoftness) ||
                    !float.IsFinite(path.Smoothness))
                { message = path.name + ": invalid path width, edge softness or smoothing."; return false; }
                if (!WaypointPathEditor.TrySampleRoutes(path, out var curves, out var junctions, out var error))
                { message = path.name + ": " + error; return false; }
                var targets = path.GroundColliders.Where(c => WaypointPathEditor.IsAllowedGround(path,c))
                    .Select(c => c.GetComponent<Renderer>()).Where(Supports).Distinct().ToArray();
                if (targets.Length == 0)
                { message = path.name + ": assign the ground collider on the object using Ground Road R1."; return false; }
                var route = new Route
                {
                    Arms = new List<(List<Vector3>, float, float)> { (curves[0], path.Width * .5f, Mathf.Max(.01f, path.EdgeSoftness)) },
                    Junctions = junctions, HalfWidth = path.Width * .5f, Fade = Mathf.Max(.01f, path.EdgeSoftness)
                };
                for (int i = 0; i < path.Branches.Count; i++)
                {
                    var branch = path.Branches[i];
                    float width = branch.Width(path);
                    float fade = branch.EdgeSoftness(path);
                    if (!float.IsFinite(width) || width <= 0 || !float.IsFinite(fade) || !float.IsFinite(branch.Smoothness(path)))
                    { message = path.name + ": invalid branch width, edge softness or smoothing."; return false; }
                    route.Arms.Add((curves[i + 1], width * .5f, Mathf.Max(.01f, fade)));
                }
                foreach(var target in targets)
                {
                    if (!receivers.TryGetValue(target, out var list)) receivers[target] = list = new List<Route>();
                    list.Add(route);
                }
            }
            if(receivers.Count==0){message="No road surfaces to rebuild."; return false;}

            string folder=AssetRoot+"/"+AssetDatabase.AssetPathToGUID(scene.path);
            var jobs = new List<(Renderer receiver, Texture2D texture, Vector4 bounds, string asset)>();
            foreach(var pair in receivers)
            {
                var b=pair.Key.bounds;
                if(b.size.x<.01f || b.size.z<.01f)
                { foreach(var job in jobs) UnityEngine.Object.DestroyImmediate(job.texture); message="Invalid ground bounds: "+pair.Key.name;return false; }
                var min = new Vector2(b.max.x,b.max.z);
                var max = new Vector2(b.min.x,b.min.z);
                foreach (var arm in pair.Value.SelectMany(route => route.Arms))
                {
                    var padding = Vector2.one * (arm.halfWidth + arm.fade + .32f);
                    foreach (var point in arm.curve)
                    {
                        var xz=new Vector2(point.x,point.z);
                        min=Vector2.Min(min,xz-padding);
                        max=Vector2.Max(max,xz+padding);
                    }
                }
                min=Vector2.Max(min,new Vector2(b.min.x,b.min.z));
                max=Vector2.Min(max,new Vector2(b.max.x,b.max.z));
                bool empty=max.x<=min.x || max.y<=min.y;
                if(empty) { min=new Vector2(b.min.x,b.min.z); max=new Vector2(b.max.x,b.max.z); }
                var size=max-min;
                var rect=new Vector4(min.x,min.y,size.x,size.y);
                int width=empty?16:Mathf.Clamp(Mathf.CeilToInt(size.x/.16f),16,2048);
                int height=empty?16:Mathf.Clamp(Mathf.CeilToInt(size.y/.16f),16,2048);
                var data=new Color[width*height];
                if (!empty)
                {
                    foreach (var arm in pair.Value.SelectMany(route => route.Arms))
                        Rasterize(data, width, height, rect, arm.curve, arm.halfWidth, arm.fade);

                    foreach (var route in pair.Value)
                        foreach (var junction in route.Junctions)
                            RasterizeJunction(data, width, height, rect, junction, route.HalfWidth, route.Fade);
                }
                var tex=new Texture2D(width,height,TextureFormat.RGBAHalf,false,true)
                { name="Baked road coverage", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear };
                tex.SetPixels(data); tex.Apply(false,false);
                string asset=folder+"/"+GlobalObjectId.GetGlobalObjectIdSlow(pair.Key).targetObjectId+".asset";
                jobs.Add((pair.Key,tex,rect,asset));
            }

            Undo.IncrementCurrentGroup();
            int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Rebuild road surface masks");
            if(!AssetDatabase.IsValidFolder(AssetRoot)) AssetDatabase.CreateFolder("Assets/Game/Art","PathMasks");
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(AssetRoot,AssetDatabase.AssetPathToGUID(scene.path));
            foreach(var job in jobs)
            {
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(job.asset);
                if(texture)
                {
                    Undo.RegisterCompleteObjectUndo(texture,"Update road coverage");
                    EditorUtility.CopySerialized(job.texture,texture);
                    UnityEngine.Object.DestroyImmediate(job.texture);
                    EditorUtility.SetDirty(texture);
                }
                else { texture=job.texture; AssetDatabase.CreateAsset(texture,job.asset); }
                var binder=job.receiver.GetComponent<GroundPathMask>();
                if(!binder) binder=Undo.AddComponent<GroundPathMask>(job.receiver.gameObject);
                Undo.RecordObject(binder,"Bind road coverage");
                binder.Configure(texture,job.bounds);
                PrefabUtility.RecordPrefabInstancePropertyModifications(binder);
                EditorUtility.SetDirty(binder);
            }
            int branchCount = activePaths.Sum(path => path.Branches.Count);
            message = $"Painted {activePaths.Length} routes with {branchCount} branches on {jobs.Count} ground surfaces. Added road triangles: 0.";
            foreach(var path in allPaths)
            {
                if(path.TryGetComponent<MeshFilter>(out var filter) && path.GeneratedMesh && filter.sharedMesh==path.GeneratedMesh)
                {
                    Undo.RecordObject(filter,"Detach obsolete road mesh"); filter.sharedMesh=null;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                    if(path.TryGetComponent<MeshRenderer>(out var renderer))
                    { Undo.RecordObject(renderer,"Disable obsolete road renderer");renderer.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); }
                }
                var so=new SerializedObject(path);
                so.FindProperty("generatedMesh").objectReferenceValue=null;
                so.FindProperty("meshOwnerId").stringValue="";
                so.FindProperty("buildSignature").stringValue="";
                so.FindProperty("lastBuildMessage").stringValue=message;
                so.ApplyModifiedProperties();
            }
            MeadowRouteExclusionBuilder.Rebuild(scene);
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            // Saving the updated texture can clear its native binding from the property block.
            foreach (var job in jobs) job.receiver.GetComponent<GroundPathMask>().Apply();
            SceneView.RepaintAll();
            Debug.Log("[DarkFantasy] "+message);
            return true;
        }

        static bool Supports(Renderer renderer) => renderer && renderer.sharedMaterials.Any(m=>m && m.shader && m.shader.name==ShaderName && m.GetFloat("_StoneMode")<.5f);

        // Each segment visits only its footprint. Maximum coverage gives clean junctions.
        public static void Rasterize(Color[] pixels,int width,int height,Vector4 rect,IReadOnlyList<Vector3> curve,float halfWidth,float fade)
        {
            float stepX=rect.z/width,stepZ=rect.w/height;
            float reach=halfWidth+fade;
            float along=0;
            for(int i=1;i<curve.Count;i++)
            {
                var a=new Vector2(curve[i-1].x,curve[i-1].z);
                var b=new Vector2(curve[i].x,curve[i].z);
                var delta=b-a;float length=delta.magnitude;if(length<.0001f)continue;
                int x0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.x,b.x)-reach-rect.x)/stepX));
                int x1=Mathf.Min(width-1,Mathf.CeilToInt((Mathf.Max(a.x,b.x)+reach-rect.x)/stepX));
                int z0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.y,b.y)-reach-rect.y)/stepZ));
                int z1=Mathf.Min(height-1,Mathf.CeilToInt((Mathf.Max(a.y,b.y)+reach-rect.y)/stepZ));
                for(int z=z0;z<=z1;z++)
                for(int x=x0;x<=x1;x++)
                {
                    var p=new Vector2(rect.x+(x+.5f)*stepX,rect.y+(z+.5f)*stepZ);
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,delta)/(length*length));
                    float distance=(p-(a+delta*t)).magnitude;
                    float coverage=1-Mathf.SmoothStep(0,1,(distance-halfWidth)/fade);
                    int index=z*width+x;
                    if(coverage>0 && (coverage>pixels[index].a || (coverage==pixels[index].a && distance<pixels[index].r)))
                        pixels[index]=new Color(distance,along+length*t,0,coverage);
                }
                along+=length;
            }
        }

        // The nearest arm can change abruptly at a fork. Fade directional ruts there without changing soil coverage.
        // Use negative blue so existing textures with positive half-widths still render as before.
        public static void RasterizeJunction(Color[] pixels, int width, int height, Vector4 rect,
            Vector3 junction, float halfWidth, float fade)
        {
            float innerRadius = halfWidth + fade;
            float feather = Mathf.Max(halfWidth, .5f);
            float reach = innerRadius + feather;
            float stepX = rect.z / width;
            float stepZ = rect.w / height;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((junction.x - reach - rect.x) / stepX));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt((junction.x + reach - rect.x) / stepX));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((junction.z - reach - rect.y) / stepZ));
            int z1 = Mathf.Min(height - 1, Mathf.CeilToInt((junction.z + reach - rect.y) / stepZ));

            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                var delta = new Vector2(rect.x + (x + .5f) * stepX - junction.x,
                    rect.y + (z + .5f) * stepZ - junction.z);
                float weight = 1 - Mathf.SmoothStep(0, 1, (delta.magnitude - innerRadius) / feather);
                int index = z * width + x;
                pixels[index].b = Mathf.Min(pixels[index].b, -weight);
            }
        }
    }
}
