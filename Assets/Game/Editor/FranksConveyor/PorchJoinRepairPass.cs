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
    public static class PorchJoinRepairPass
    {
        private const string GroupName = "Porch join | sealed oak soffit";
        private const string PorchName = "Meshy porch | fitted main entrance";
        private const string Output = "output/porch-join";
        private const string AssetsRoot = "Assets/Game/Art/TerrainRemodel";

        [MenuItem("Dark Fantasy/Franks Conveyor/Repair Porch Underside Join")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in stable Edit Mode.");
            var objects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            if (objects.Any(t => t.name == GroupName)) { Debug.Log("[DarkFantasy] Porch join already repaired."); return; }
            var porch = objects.Single(t => t.name == PorchName).GetComponent<MeshFilter>();
            var door = objects.Single(t => t.name == "Front door | locked at night");
            var stairs = objects.Where(t => t.name == "Front stair").Select(t => t.GetComponent<Collider>()).ToArray();
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Old_oak.mat");
            if (!porch || !porch.sharedMesh || !porch.sharedMesh.isReadable || !wood || stairs.Length != 3 || stairs.Any(c => !c))
                throw new InvalidOperationException("Expected readable fitted porch, original three entry stairs and oak material.");
            if (!AssetDatabase.GetAssetPath(porch.sharedMesh).EndsWith("/PorchAtFacade.asset", StringComparison.Ordinal))
                throw new InvalidOperationException("Run only on the existing facade-trimmed porch; this does not replace other porch variants.");
            Physics.SyncTransforms();
            Bounds bounds = porch.GetComponent<MeshRenderer>().bounds;
            float stairTop = stairs.Max(c => c.bounds.max.y);
            float y = stairTop + 2.49f;
            float minZ = bounds.min.z + .34f;
            float maxZ = bounds.max.z + .17f;
            float width = Mathf.Min(bounds.size.x - 1.26f, 4.98f);
            float x = bounds.center.x;
            if (width < 4.5f || maxZ - minZ < 4f || maxZ > door.position.z + .12f ||
                bounds.max.y - y < 1.5f || porch.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("The current porch differs from the audited fit; inspect instead of applying the known repair.");

            var fixedPorch = RemoveInternalPanel(porch, x, y, minZ, maxZ, out int trianglesRemoved);
            var soffit = BuildSoffit(width, maxZ - minZ);
            Directory.CreateDirectory(Output);
            string suffix = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            File.Copy(scene.path, Output + "/before-" + suffix + ".unity");
            string folder = AssetsRoot + "/PorchJoin_" + suffix;
            AssetDatabase.CreateFolder(AssetsRoot, "PorchJoin_" + suffix);
            AssetDatabase.CreateAsset(fixedPorch, folder + "/PorchShell.asset");
            AssetDatabase.CreateAsset(soffit, folder + "/SealedOakSoffit.asset");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Repair porch underside join");
            try
            {
                Undo.RecordObject(porch, "Remove detached internal cross panel");
                porch.sharedMesh = fixedPorch;
                PrefabUtility.RecordPrefabInstancePropertyModifications(porch);
                var cover = new GameObject(GroupName);
                Undo.RegisterCreatedObjectUndo(cover, "Seal porch underside");
                cover.transform.SetParent(porch.transform.parent, false);
                cover.transform.position = new Vector3(x, y, (minZ + maxZ) * .5f);
                cover.AddComponent<MeshFilter>().sharedMesh = soffit;
                cover.AddComponent<MeshRenderer>().sharedMaterial = wood;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save porch repair.");
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(group);
                File.WriteAllText(Output + "/result.txt",
                    $"Removed detached interior panel ({trianglesRemoved} triangles). Preserved existing exterior gable, columns, lantern, Frank, door and all colliders.\n" +
                    $"Closed oak soffit width={width:F3}, z={minZ:F3}..{maxZ:F3}, lower face y={y-.025f:F3}; stair clearance={y-.025f-stairTop:F3}m.\n" +
                    "Review the underside looking up from the threshold and the exterior silhouette in actual Game View.\n");
                Debug.Log("[DarkFantasy] Porch underside sealed; see " + Output + "/result.txt.");
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        private static Mesh RemoveInternalPanel(MeshFilter filter, float center, float y, float minZ, float maxZ, out int count)
        {
            var source = filter.sharedMesh;
            var vertices = source.vertices.Select(filter.transform.TransformPoint).ToArray();
            var slots = Enumerable.Range(0, source.subMeshCount).Select(slot => source.GetTriangles(slot)).ToArray();
            var parent = Enumerable.Range(0, vertices.Length).ToArray();
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[Mathf.Max(a, b)] = Mathf.Min(a, b); }
            var vertexByPosition = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 10000);
                if (vertexByPosition.TryGetValue(key, out int prior)) Join(i, prior);
                else vertexByPosition.Add(key, i);
            }
            foreach (var triangles in slots)
                for (int i = 0; i < triangles.Length; i += 3)
                { Join(triangles[i], triangles[i+1]); Join(triangles[i], triangles[i+2]); }
            var components = new Dictionary<int, Bounds>();
            foreach (var index in slots.SelectMany(t => t))
            {
                int root = Find(index);
                if (!components.TryGetValue(root, out var bounds)) bounds = new Bounds(vertices[index], Vector3.zero);
                bounds.Encapsulate(vertices[index]);
                components[root] = bounds;
            }
            var remove = components.Where(pair =>
            {
                Bounds b = pair.Value;
                return b.min.x > center - 1.72f && b.max.x < center + 1.72f && b.size.x > 1.8f &&
                    b.min.y > y - .04f && b.max.y < y + .40f && b.size.y < .35f &&
                    b.min.z > minZ + .45f && b.max.z < maxZ - .30f && b.size.z < .95f;
            }).Select(pair => pair.Key).ToHashSet();
            if (remove.Count != 1) throw new InvalidOperationException($"Expected one known central cross-panel, found {remove.Count}.");
            var clone = UnityEngine.Object.Instantiate(source);
            clone.name = "Porch shell | internal cross-panel removed";
            count = 0;
            for (int slot = 0; slot < slots.Length; slot++)
            {
                var triangles = slots[slot];
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    if (remove.Contains(Find(triangles[i]))) { count++; continue; }
                    kept.Add(triangles[i]); kept.Add(triangles[i+1]); kept.Add(triangles[i+2]);
                }
                clone.SetTriangles(kept, slot, false);
            }
            if (count < 8 || count > 30) throw new InvalidOperationException($"Unexpected internal panel size ({count} triangles).");
            return clone;
        }

        private static Mesh BuildSoffit(float width, float depth)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shift)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                float along = (b-a).magnitude * .9f, across = (c-b).magnitude * .9f;
                uv.Add(new Vector2(shift,0)); uv.Add(new Vector2(shift+along,0));
                uv.Add(new Vector2(shift+along,across)); uv.Add(new Vector2(shift,across));
                triangles.AddRange(new[] { i,i+1,i+2, i,i+2,i+3 });
            }
            void Box(float x0, float x1, float y0, float y1, float z0, float z1, float shift)
            {
                var a = new Vector3(x0,y0,z0); var b = new Vector3(x1,y0,z0);
                var c = new Vector3(x1,y0,z1); var d = new Vector3(x0,y0,z1);
                var e = new Vector3(x0,y1,z0); var f = new Vector3(x1,y1,z0);
                var g = new Vector3(x1,y1,z1); var h = new Vector3(x0,y1,z1);
                Quad(a,b,c,d,shift); Quad(e,h,g,f,shift);
                Quad(a,e,f,b,shift); Quad(d,c,g,h,shift);
                Quad(a,d,h,e,shift); Quad(b,f,g,c,shift);
            }
            float half = width * .5f, front = -depth * .5f, back = depth * .5f;
            Box(-half, half, 0, .105f, front, back, 0);
            const int planks = 11;
            for (int i = 0; i < planks; i++)
            {
                float x = Mathf.Lerp(-half, half, (float)i / planks);
                float next = Mathf.Lerp(-half, half, (float)(i+1) / planks);
                Box(x+.005f, next-.005f, -.025f, 0, front+.015f, back-.012f, i*.271f);
            }
            var mesh = new Mesh { name = "Closed oak porch soffit" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
