using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [CustomEditor(typeof(FenceRoute))]
    public sealed class FenceRouteEditor : Editor
    {
        [MenuItem("Dark Fantasy/Environment/Create Fence Route")]
        private static void Create()
        {
            var go = new GameObject("Fence route");
            Undo.RegisterCreatedObjectUndo(go, "Create fence route");
            var route = Undo.AddComponent<FenceRoute>(go);
            Append(route); Append(route);
            Selection.activeGameObject = go;
            Debug.Log("[DarkFantasy] Fence route created: 2 points. Assign a bank and ground colliders.");
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var route = (FenceRoute)target;
            EditorGUILayout.HelpBox("Move points, then rebuild. Sections contain rails only; posts are separate. Rebuild replaces only this route's generated group. No runtime updates.", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Append point")) Append(route);
                if (GUILayout.Button("Rebuild fence"))
                {
                    try { Build(route); }
                    catch (Exception e) { Debug.LogError("[DarkFantasy] Fence unchanged: " + e.Message, route); }
                }
            }
        }

        private static void Append(FenceRoute route)
        {
            var go = new GameObject("Point " + route.Points.Count);
            Undo.RegisterCreatedObjectUndo(go, "Append fence point");
            go.transform.SetParent(route.transform, false);
            Undo.AddComponent<FencePoint>(go);
            int n = route.Points.Count;
            Vector3 direction = n > 1 && route.Points[n - 1] && route.Points[n - 2]
                ? (route.Points[n - 1].position - route.Points[n - 2].position).normalized : Vector3.right;
            go.transform.position = n > 0 && route.Points[n - 1]
                ? route.Points[n - 1].position + direction * 4 : route.transform.position;
            var so = new SerializedObject(route);
            var points = so.FindProperty("points");
            points.arraySize++;
            points.GetArrayElementAtIndex(points.arraySize - 1).objectReferenceValue = go.transform;
            so.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            var route = (FenceRoute)target;
            for (int i = 0; i < route.Points.Count; i++)
            {
                var p = route.Points[i]; if (!p) continue;
                Handles.Label(p.position + Vector3.up * .3f, "Fence " + i);
                if (i > 0 && route.Points[i - 1]) Handles.DrawLine(route.Points[i - 1].position, p.position);
                EditorGUI.BeginChangeCheck();
                var position = Handles.PositionHandle(p.position, Quaternion.identity);
                if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(p, "Move fence point"); p.position = position; }
            }
        }

        private static Vector3 Ground(FenceRoute route, Vector3 p)
        {
            if (!route.SnapToGround) return p;
            var ray = new Ray(p + Vector3.up * route.RayAbove, Vector3.down);
            float closest = float.PositiveInfinity;
            Vector3 point = default;
            foreach (var c in route.Ground)
                if (c && c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger &&
                    c.Raycast(ray, out var hit, route.RayAbove + route.RayBelow) && hit.distance < closest)
                { closest = hit.distance; point = hit.point; }
            if (float.IsPositiveInfinity(closest)) throw new InvalidOperationException("No allowed ground below " + p);
            return point;
        }

        public static void Build(FenceRoute route)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play Mode first.");
            if (!route.Bank || !route.Bank.Post || route.Bank.NativeLength < .1f || route.Points.Count < 2)
                throw new InvalidOperationException("Assign bank, post and at least two points.");
            if ((route.transform.lossyScale - Vector3.one).sqrMagnitude > .000001f)
                throw new InvalidOperationException("Fence route and ancestors must have unit scale.");
            var variants = route.Bank.Sections.Where(p => p).Distinct().ToArray();
            if (variants.Any(p => p.transform.localScale != Vector3.one) || route.Bank.Post.transform.localScale != Vector3.one)
                throw new InvalidOperationException("Prefab roots must have unit scale; scale the mesh child instead.");
            if (variants.Length < 2) throw new InvalidOperationException("Bank needs at least two distinct sections.");
            if (!PrefabUtility.IsPartOfPrefabAsset(route.Bank.Post) || variants.Any(p => !PrefabUtility.IsPartOfPrefabAsset(p)))
                throw new InvalidOperationException("Use prefab assets, not scene objects.");
            if (route.Generated && route.Generated.parent != route.transform)
                throw new InvalidOperationException("Generated group ownership changed; refusing to replace it.");
            if (route.Ground.Any(c => c && route.Generated && c.transform.IsChildOf(route.Generated)))
                throw new InvalidOperationException("Generated fence cannot be a ground collider.");
            if (route.Points.Any(p => !p)) throw new InvalidOperationException("Remove empty point slots.");
            Physics.SyncTransforms();
            var nodes = new List<Vector3>();
            var heights = new List<float>();
            var offsets = new List<float>();
            var solid = new List<bool>();
            for (int i = 1; i < route.Points.Count; i++)
            {
                var a = route.Points[i - 1].position; var b = route.Points[i].position;
                float length = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                if (length < .1f) throw new InvalidOperationException("Points are coincident or vertically stacked.");
                // Divide each authored segment independently so appending a point preserves the old route.
                int spans = Mathf.Max(1, Mathf.RoundToInt(length / route.Bank.NativeLength));
                if (nodes.Count + spans > 4096) throw new InvalidOperationException("Route exceeds 4096 posts.");
                var pa = route.Points[i - 1].GetComponent<FencePoint>();
                var pb = route.Points[i].GetComponent<FencePoint>();
                for (int j = i == 1 ? 0 : 1; j <= spans; j++)
                {
                    if (j > 0) solid.Add(pa && pa.SolidToNext);
                    float t = j / (float)spans;
                    float offset = Mathf.Lerp(pa ? pa.BaseOffset : 0, pb ? pb.BaseOffset : 0, t);
                    offsets.Add(offset);
                    nodes.Add(Ground(route, Vector3.Lerp(a, b, t)) + Vector3.up * offset);
                    heights.Add(route.Height * Mathf.Lerp(pa ? pa.HeightMultiplier : 1, pb ? pb.HeightMultiplier : 1, t));
                }
            }
            for (int i = 1; i < nodes.Count; i++)
            {
                var d = nodes[i] - nodes[i - 1];
                if (Mathf.Atan2(Mathf.Abs(d.y), new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg > route.MaxSlope)
                    throw new InvalidOperationException("Slope exceeds limit at span " + i);
                for (int j = 1; j <= 3; j++)
                {
                    var p = Vector3.Lerp(nodes[i - 1], nodes[i], j / 4f);
                    if (route.SnapToGround && Mathf.Abs(Ground(route, p).y + Mathf.Lerp(offsets[i - 1], offsets[i], j / 4f) - p.y) > route.GroundTolerance)
                        throw new InvalidOperationException("Ground crosses or drops below span " + i + "; add a route point.");
                }
            }
            int[] sequence = FenceSequence.Choose(variants.Length, nodes.Count - 1, route.Seed);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Rebuild fence");
            try
            {
                var root = new GameObject("Generated fence");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, route.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(root, "Build fence");
                Undo.SetTransformParent(root.transform, route.transform, "Build fence");
                for (int i = 0; i < nodes.Count; i++)
                {
                    if ((i != 0 || route.StartPost) && (i != nodes.Count - 1 || route.EndPost))
                    {
                    var post = (GameObject)PrefabUtility.InstantiatePrefab(route.Bank.Post, root.transform);
                    Undo.RegisterCreatedObjectUndo(post, "Build fence post");
                    post.transform.position = nodes[i];
                    post.transform.localScale = new Vector3(1, heights[i] / route.Bank.NativeHeight, 1);
                    var dir = nodes[Math.Min(i + 1, nodes.Count - 1)] - nodes[Math.Max(0, i - 1)]; dir.y = 0;
                    post.transform.rotation = Quaternion.FromToRotation(Vector3.right, dir.normalized);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(post.transform);
                    }
                    if (i == nodes.Count - 1) continue;
                    var rail = (GameObject)PrefabUtility.InstantiatePrefab(variants[sequence[i]], root.transform);
                    Undo.RegisterCreatedObjectUndo(rail, "Build fence section");
                    var delta = nodes[i + 1] - nodes[i];
                    rail.transform.position = nodes[i];
                    rail.transform.rotation = Quaternion.FromToRotation(Vector3.right, delta.normalized);
                    var section = rail.GetComponent<FenceSection>();
                    if (section && section.Rails != null)
                    {
                        rail.transform.rotation = Quaternion.identity;
                        foreach (var member in section.Rails)
                        {
                            float fraction = member.localPosition.y / route.Bank.NativeHeight;
                            var start = nodes[i] + Vector3.up * (fraction * heights[i]);
                            var end = nodes[i + 1] + Vector3.up * (fraction * heights[i + 1]);
                            member.position = start;
                            member.rotation = Quaternion.FromToRotation(Vector3.right, (end - start).normalized);
                            member.localScale = new Vector3((end - start).magnitude / route.Bank.NativeLength, 1, 1);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(member);
                        }
                    }
                    else
                        rail.transform.localScale = new Vector3(delta.magnitude / route.Bank.NativeLength,
                            (heights[i] + heights[i + 1]) / (2 * route.Bank.NativeHeight), 1);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rail.transform);
                    if (solid[i])
                    {
                        var barrier = new GameObject("Solid fence span", typeof(BoxCollider));
                        Undo.RegisterCreatedObjectUndo(barrier, "Build cliff fence collision");
                        Undo.SetTransformParent(barrier.transform, root.transform, "Build cliff fence collision");
                        var flat = new Vector3(delta.x, 0, delta.z);
                        float height = Mathf.Max(heights[i], heights[i + 1]);
                        barrier.transform.SetPositionAndRotation((nodes[i] + nodes[i + 1]) * .5f +
                            Vector3.up * (height * .5f - .07f), Quaternion.FromToRotation(Vector3.right, flat.normalized));
                        barrier.GetComponent<BoxCollider>().size = new Vector3(flat.magnitude + .18f, height + Mathf.Abs(delta.y) + .20f, .28f);
                    }
                }
                if (route.Generated) Undo.DestroyObjectImmediate(route.Generated.gameObject);
                var so = new SerializedObject(route);
                so.FindProperty("generated").objectReferenceValue = root.transform;
                so.ApplyModifiedProperties();
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(route.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"[DarkFantasy] Fence rebuilt: {nodes.Count} posts, {sequence.Length} spans.", route);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }
}
