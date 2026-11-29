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
        private readonly RoutePointEditor pointEditor = new RoutePointEditor();
        private const float PointSpacing = 4;
        private const int MaximumPosts = 4096;
        private const string FarmStylePath = "Assets/Game/Art/FarmFences/FarmFenceBank.asset";

        [MenuItem("Dark Fantasy/Environment/Create Fence Route")]
        private static void Create()
        {
            var go = new GameObject("Fence route");
            Undo.RegisterCreatedObjectUndo(go, "Create fence route");
            var route = Undo.AddComponent<FenceRoute>(go);
            ChooseStyle(route, AssetDatabase.LoadAssetAtPath<FenceBank>(FarmStylePath));
            RoutePointEditor.Append(route, route.Points, null, -1, Vector3.right, PointSpacing, true);
            RoutePointEditor.Append(route, route.Points, null, -1, Vector3.right, PointSpacing, true);
            Selection.activeGameObject = go;
            Debug.Log("[DarkFantasy] Fence route created: 2 points. Choose a fence style and assign ground colliders.");
        }

        public override void OnInspectorGUI()
        {
            var route = (FenceRoute)target;
            serializedObject.Update();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("bank"), new GUIContent("Fence style"));
                if (GUILayout.Button("Choose style", GUILayout.ExpandWidth(false))) ShowStyles(route);
            }
            DrawPropertiesExcluding(serializedObject, "m_Script", "bank");
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox("Choose a style and click Rebuild fence to apply it. Select a route point to move it or start a branch.", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(route)))
            {
                pointEditor.DrawControls(route, route.Points, route.Branches, Vector3.right, PointSpacing, true);
                if (GUILayout.Button("Rebuild fence"))
                {
                    try { Build(route); }
                    catch (Exception e) { Debug.LogError("[DarkFantasy] Fence unchanged: " + e.Message, route); }
                }
            }
        }

        private static void ShowStyles(FenceRoute route)
        {
            var menu = new GenericMenu();
            var styles = AssetDatabase.FindAssets("t:FenceBank").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<FenceBank>).Where(style => style)
                .OrderBy(style => style.name, StringComparer.OrdinalIgnoreCase);
            foreach (var style in styles)
                menu.AddItem(new GUIContent(ObjectNames.NicifyVariableName(style.name)), route.Bank == style,
                    () => ChooseStyle(route, style));
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent("No fence styles in the project"));
            menu.ShowAsContext();
        }

        internal static void ChooseStyle(FenceRoute route, FenceBank style)
        {
            if (!route || route.Bank == style) return;
            var settings = new SerializedObject(route);
            settings.FindProperty("bank").objectReferenceValue = style;
            settings.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            var route = (FenceRoute)target;
            if (RouteBranch.TryGetChains(route.Points, route.Branches, out var chains, out _))
                foreach (var chain in chains)
                    for (int i = 1; i < chain.Count; i++)
                        Handles.DrawLine(chain[i - 1].position, chain[i].position);
            pointEditor.DrawHandles(route.Points, route.Branches, Repaint);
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
            if (!route.Bank || !route.Bank.Post || route.Points.Count < 2)
                throw new InvalidOperationException("Assign a fence style with a post prefab and at least two points.");
            if (!float.IsFinite(route.Bank.NativeLength) || route.Bank.NativeLength < .1f ||
                !float.IsFinite(route.Bank.NativeHeight) || route.Bank.NativeHeight <= 0)
                throw new InvalidOperationException("Fence style dimensions must be finite and positive.");
            if ((route.transform.lossyScale - Vector3.one).sqrMagnitude > .000001f)
                throw new InvalidOperationException("Fence route and ancestors must have unit scale.");
            var variants = route.Bank.Sections.Where(p => p).Distinct().ToArray();
            if (variants.Any(p => p.transform.localScale != Vector3.one) || route.Bank.Post.transform.localScale != Vector3.one)
                throw new InvalidOperationException("Prefab roots must have unit scale; scale the mesh child instead.");
            if (variants.Length == 0) throw new InvalidOperationException("Assign at least one section prefab in the fence bank.");
            if (!PrefabUtility.IsPartOfPrefabAsset(route.Bank.Post) || variants.Any(p => !PrefabUtility.IsPartOfPrefabAsset(p)))
                throw new InvalidOperationException("Use prefab assets, not scene objects.");
            if (route.Generated && route.Generated.parent != route.transform)
                throw new InvalidOperationException("Generated group ownership changed; refusing to replace it.");
            if (route.Ground.Any(c => c && route.Generated && c.transform.IsChildOf(route.Generated)))
                throw new InvalidOperationException("Generated fence cannot be a ground collider.");
            if (!RouteBranch.TryGetChains(route.Points, route.Branches, out var chains, out var error))
                throw new InvalidOperationException(error);
            Physics.SyncTransforms();
            var nodes = new List<Node>();
            var spans = new List<(Node start, Node end, bool solid)>();
            var authoredNodes = new Dictionary<Transform, Node>();

            foreach (var chain in chains)
            {
                bool isMain = chain == route.Points;
                var anchor = chain[0];
                Node last;
                if (isMain)
                {
                    last = SampleNode(route, anchor.position, anchor.GetComponent<FencePoint>(),
                        anchor.GetComponent<FencePoint>(), 0);
                    last.HasPost = route.StartPost;
                    nodes.Add(last);
                    authoredNodes[anchor] = last;
                }
                else
                {
                    last = authoredNodes[anchor];
                    last.HasPost = true;
                }

                for (int i = 1; i < chain.Count; i++)
                {
                    var a = chain[i - 1];
                    var b = chain[i];
                    var pa = a.GetComponent<FencePoint>();
                    var pb = b.GetComponent<FencePoint>();
                    float length = Vector2.Distance(new Vector2(a.position.x, a.position.z),
                        new Vector2(b.position.x, b.position.z));
                    if (!float.IsFinite(length) || length < .1f)
                        throw new InvalidOperationException("Fence points must be finite and at least 0.1 m apart horizontally.");
                    // Divide each authored segment independently so appending a point preserves the old route.
                    int count = Mathf.Max(1, Mathf.RoundToInt(length / route.Bank.NativeLength));
                    if (count > MaximumPosts - nodes.Count)
                        throw new InvalidOperationException($"Route exceeds {MaximumPosts} posts.");

                    for (int j = 1; j <= count; j++)
                    {
                        float t = j / (float)count;
                        var next = SampleNode(route, Vector3.Lerp(a.position, b.position, t), pa, pb, t);
                        ValidateSpan(route, last, next, spans.Count + 1);
                        next.Previous = last;
                        // A branch starts at an existing node; keep the original post orientation.
                        if (isMain || i > 1 || j > 1) last.Next = next;
                        if (route.Bank.KeepSectionsUpright)
                        {
                            float top = Mathf.Max(last.Top, next.Top);
                            last.SectionTop = Mathf.Max(last.SectionTop, top);
                            next.SectionTop = Mathf.Max(next.SectionTop, top);
                        }
                        spans.Add((last, next, pa && pa.SolidToNext));
                        nodes.Add(next);
                        last = next;
                    }

                    authoredNodes[b] = last;
                }

                if (isMain) last.HasPost = route.EndPost;
            }

            int[] sequence = FenceSequence.Choose(variants.Length, spans.Count, route.Seed);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Rebuild fence");
            try
            {
                var root = new GameObject("Generated fence");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, route.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(root, "Build fence");
                Undo.SetTransformParent(root.transform, route.transform, "Build fence");
                foreach (var node in nodes)
                {
                    if (!node.HasPost) continue;
                    var post = (GameObject)PrefabUtility.InstantiatePrefab(route.Bank.Post, root.transform);
                    Undo.RegisterCreatedObjectUndo(post, "Build fence post");
                    post.transform.position = node.Position;
                    float height = Mathf.Max(node.Height, node.SectionTop - node.Position.y);
                    post.transform.localScale = new Vector3(1, height / route.Bank.NativeHeight, 1);
                    var direction = (node.Next ?? node).Position - (node.Previous ?? node).Position;
                    direction.y = 0;
                    post.transform.rotation = SpanRotation(direction);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(post.transform);
                }

                for (int i = 0; i < spans.Count; i++)
                {
                    var (start, end, solid) = spans[i];
                    BuildSpan(route, root.transform, variants[sequence[i]], start, end, solid);
                }
                if (route.Generated) Undo.DestroyObjectImmediate(route.Generated.gameObject);
                var so = new SerializedObject(route);
                so.FindProperty("generated").objectReferenceValue = root.transform;
                so.ApplyModifiedProperties();
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(route.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"[DarkFantasy] Fence rebuilt: {nodes.Count(node => node.HasPost)} posts, {spans.Count} spans.", route);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        private sealed class Node
        {
            public Vector3 Position;
            public float Height;
            public float Offset;
            public float Top => Position.y + Height;
            public float SectionTop = float.NegativeInfinity;
            public bool HasPost = true;
            public Node Previous;
            public Node Next;
        }

        private static Node SampleNode(FenceRoute route, Vector3 position, FencePoint from, FencePoint to, float t)
        {
            float offset = Mathf.Lerp(from ? from.BaseOffset : 0, to ? to.BaseOffset : 0, t);
            return new Node
            {
                Position = Ground(route, position) + Vector3.up * offset,
                Height = route.Height * Mathf.Lerp(from ? from.HeightMultiplier : 1, to ? to.HeightMultiplier : 1, t),
                Offset = offset
            };
        }

        private static void ValidateSpan(FenceRoute route, Node start, Node end, int span)
        {
            var delta = end.Position - start.Position;
            if (Mathf.Atan2(Mathf.Abs(delta.y), new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg > route.MaxSlope)
                throw new InvalidOperationException("Slope exceeds limit at span " + span);
            if (!route.SnapToGround) return;
            for (int j = 1; j <= 3; j++)
            {
                float t = j / 4f;
                var point = Vector3.Lerp(start.Position, end.Position, t);
                if (Mathf.Abs(Ground(route, point).y + Mathf.Lerp(start.Offset, end.Offset, t) - point.y) > route.GroundTolerance)
                    throw new InvalidOperationException("Ground crosses or drops below span " + span + "; add a route point.");
            }
        }

        public static Quaternion SpanRotation(Vector3 direction)
        {
            // At 180 degrees FromToRotation can roll the fence upside down.
            if (direction.x < 0 && direction.y == 0 && direction.z == 0)
                return Quaternion.AngleAxis(180, Vector3.up);
            return Quaternion.FromToRotation(Vector3.right, direction.normalized);
        }

        private static void BuildSpan(FenceRoute route, Transform root, GameObject prefab, Node start, Node end, bool solid)
        {
            var rail = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            Undo.RegisterCreatedObjectUndo(rail, "Build fence section");
            var delta = end.Position - start.Position;
            rail.transform.position = start.Position;
            var section = rail.GetComponent<FenceSection>();
            if (route.Bank.KeepSectionsUpright)
            {
                // A level section reaches both bases and both tops without pulling its ends out of their posts.
                float bottom = Mathf.Min(start.Position.y, end.Position.y);
                var horizontal = new Vector3(delta.x, 0, delta.z);
                rail.transform.position = new Vector3(start.Position.x, bottom, start.Position.z);
                rail.transform.rotation = SpanRotation(horizontal);
                rail.transform.localScale = new Vector3(horizontal.magnitude / route.Bank.NativeLength,
                    (Mathf.Max(start.Top, end.Top) - bottom) / route.Bank.NativeHeight, 1);
            }
            else if (section && section.Rails != null)
            {
                rail.transform.rotation = Quaternion.identity;
                foreach (var member in section.Rails)
                {
                    float fraction = member.localPosition.y / route.Bank.NativeHeight;
                    var railStart = start.Position + Vector3.up * (fraction * start.Height);
                    var railEnd = end.Position + Vector3.up * (fraction * end.Height);
                    member.position = railStart;
                    member.rotation = SpanRotation(railEnd - railStart);
                    member.localScale = new Vector3((railEnd - railStart).magnitude / route.Bank.NativeLength, 1, 1);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(member);
                }
            }
            else
            {
                rail.transform.rotation = SpanRotation(delta);
                rail.transform.localScale = new Vector3(delta.magnitude / route.Bank.NativeLength,
                    (start.Height + end.Height) / (2 * route.Bank.NativeHeight), 1);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(rail.transform);

            if (!solid) return;
            var barrier = new GameObject("Solid fence span", typeof(BoxCollider));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(barrier, route.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(barrier, "Build cliff fence collision");
            Undo.SetTransformParent(barrier.transform, root, "Build cliff fence collision");
            var flat = new Vector3(delta.x, 0, delta.z);
            float height = Mathf.Max(start.Height, end.Height);
            barrier.transform.SetPositionAndRotation((start.Position + end.Position) * .5f +
                Vector3.up * (height * .5f - .07f), SpanRotation(flat));
            barrier.GetComponent<BoxCollider>().size = new Vector3(flat.magnitude + .18f, height + Mathf.Abs(delta.y) + .20f, .28f);
        }
    }
}
