using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [CustomEditor(typeof(WaypointPath))]
    public sealed class WaypointPathEditor : Editor
    {
        private readonly RoutePointEditor pointEditor = new RoutePointEditor();
        private bool showBranchSurfaces;
        private const float PointSpacing = 3;
        private const float MaskSampleSpacing = .5f;
        private const int MaximumRows = 2048;
        private const float PointEpsilon = .001f;

        [MenuItem("Dark Fantasy/Environment/Create Waypoint Path")]
        public static void CreatePath()
        {
            var go = new GameObject("Waypoint path");
            Undo.RegisterCreatedObjectUndo(go, "Create waypoint path");
            var path = Undo.AddComponent<WaypointPath>(go);
            if (SceneView.lastActiveSceneView) go.transform.position = SceneView.lastActiveSceneView.pivot;
            AddPoint(path); AddPoint(path);
            Selection.activeGameObject = go;
            Debug.Log("[DarkFantasy] Created waypoint path with 2 points. Assign a ground collider before rebuilding.", path);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();
            var path = (WaypointPath)target;
            EditorGUILayout.HelpBox("Select a point in the Scene view or below and click Start branch here. Move the new point, then rebuild the surface mask.", MessageType.Info);
            if (!string.IsNullOrEmpty(path.LastBuildMessage)) EditorGUILayout.HelpBox(path.LastBuildMessage, MessageType.None);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(path)))
            {
                pointEditor.DrawControls(path, path.Points, path.Branches, path.transform.forward, PointSpacing, false);
                DrawBranchSurfaces(path);
                if (GUILayout.Button("Rebuild surface mask") && !BuildAndSave(path, "", out var message))
                    Debug.LogWarning("[DarkFantasy] " + message, path);
            }
        }

        private void DrawBranchSurfaces(WaypointPath path)
        {
            if (!path.Branches.Any(branch => branch.PreserveSourceCurve)) return;
            showBranchSurfaces = EditorGUILayout.Foldout(showBranchSurfaces, "Branch surfaces", true);
            if (!showBranchSurfaces) return;

            serializedObject.Update();
            var branches = serializedObject.FindProperty("branches");
            using (new EditorGUI.IndentLevelScope())
                for (int i = 0; i < path.Branches.Count; i++)
                {
                    if (!path.Branches[i].PreserveSourceCurve) continue;
                    var branch = branches.GetArrayElementAtIndex(i);
                    EditorGUILayout.LabelField($"Branch {i + 1}", EditorStyles.boldLabel);
                    EditorGUILayout.PropertyField(branch.FindPropertyRelative("width"));
                    EditorGUILayout.PropertyField(branch.FindPropertyRelative("edgeSoftness"));
                    EditorGUILayout.PropertyField(branch.FindPropertyRelative("smoothness"));
                }
            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            var path = (WaypointPath)target;
            using var drawing = new Handles.DrawingScope(new Color(.9f, .7f, .25f));
            if (TrySampleRoutes(path, out var curves, out _, out _))
                foreach (var curve in curves)
                    Handles.DrawAAPolyLine(2, curve.ToArray());
            pointEditor.DrawHandles(path.Points, path.Branches, Repaint);
        }

        public static void AddPoint(WaypointPath path)
        {
            RoutePointEditor.Append(path, path.Points, null, -1, path.transform.forward, PointSpacing, false);
        }

        public static void RemovePoint(WaypointPath path, int index)
        {
            if (index >= 0 && index < path.Points.Count) RoutePointEditor.Remove(path, -1, index);
        }

        public static bool TrySampleRoutes(WaypointPath path, out List<List<Vector3>> curves,
            out HashSet<Vector3> junctions, out string error)
        {
            curves = new List<List<Vector3>>();
            junctions = new HashSet<Vector3>();
            if (!RouteBranch.TryGetChains(path.Points, path.Branches, out var chains, out error)) return false;

            var pointsOnCurve = new HashSet<Transform>(path.CurveJunctions);
            var known = new HashSet<Transform>(chains.SelectMany(chain => chain));
            var anchors = new HashSet<Transform>(path.Branches.Select(branch => branch.Anchor));
            foreach (var branch in path.Branches.Where(branch => branch.EndAnchor))
            {
                if (!known.Contains(branch.EndAnchor))
                {
                    error = "A returning branch must end at an existing point in the route.";
                    return false;
                }
                anchors.Add(branch.EndAnchor);
            }

            foreach (var anchor in anchors) junctions.Add(anchor.position);
            var pinned = new HashSet<Vector3>(anchors.Where(anchor => !pointsOnCurve.Contains(anchor))
                .Select(anchor => anchor.position));
            for (int i = 0; i < chains.Count; i++)
            {
                var chain = chains[i];
                var branch = i == 0 ? null : path.Branches[i - 1];
                if (chain.Any(point => point.parent != path.transform))
                {
                    error = "Route points must be direct children of the path.";
                    return false;
                }

                // Imported arms keep their original curve between the short links to the shared points.
                bool preserve = branch != null && branch.PreserveSourceCurve &&
                    branch.Points.Count(point => !pointsOnCurve.Contains(point)) >= 2;
                var source = preserve ? branch.Points : chain;
                bool IsInsertedJunction(Transform point) => pointsOnCurve.Contains(point) &&
                    (branch == null || branch.Anchor != point);
                var controls = source.Where(point => !IsInsertedJunction(point)).Select(point => point.position).ToArray();
                if (path.Branches.Count > 0)
                    for (int k = 1; k < controls.Length; k++)
                        if (HorizontalDistance(controls[k - 1], controls[k]) <= PointEpsilon)
                        {
                            error = "Separate coincident points before rebuilding a branched path.";
                            return false;
                        }
                float smoothing = branch?.Smoothness(path) ?? path.Smoothness;
                if (!TrySampleCenterline(controls, float.MaxValue, MaskSampleSpacing, out var curve, out error, smoothing, pinned))
                    return false;

                // Points inserted on an existing curve leave its tangents alone until moved off it.
                var moved = source.Where(point => IsInsertedJunction(point) &&
                    DistanceToCurveSquared(point.position, curve) > CurvePointTolerance * CurvePointTolerance).ToArray();
                if (moved.Length > 0)
                {
                    var movedPoints = new HashSet<Transform>(moved);
                    var movedPins = new HashSet<Vector3>(pinned);
                    movedPins.UnionWith(moved.Select(point => point.position));
                    controls = source.Where(point => !IsInsertedJunction(point) || movedPoints.Contains(point))
                        .Select(point => point.position).ToArray();
                    if (!TrySampleCenterline(controls, float.MaxValue, MaskSampleSpacing, out curve, out error, smoothing, movedPins))
                        return false;
                }

                if (preserve && HorizontalDistance(branch.Anchor.position, curve[0]) > PointEpsilon)
                    curve.Insert(0, branch.Anchor.position);
                if (branch != null && branch.EndAnchor && HorizontalDistance(branch.EndAnchor.position, curve.Last()) > PointEpsilon)
                    curve.Add(branch.EndAnchor.position);
                curves.Add(curve);
            }
            return true;
        }

        private const float CurvePointTolerance = .02f;

        private static float DistanceToCurveSquared(Vector3 position, IReadOnlyList<Vector3> curve)
        {
            float distance = float.PositiveInfinity;
            for (int i = 1; i < curve.Count; i++)
            {
                Vector3 offset = Flat(position - curve[i - 1]);
                Vector3 delta = Flat(curve[i] - curve[i - 1]);
                float t = Mathf.Clamp01(Vector3.Dot(offset, delta) / delta.sqrMagnitude);
                distance = Mathf.Min(distance, (offset - delta * t).sqrMagnitude);
            }
            return distance;
        }

        // Older scene tools can call this without generating a mesh or choosing an asset.
        public static bool BuildAndSave(WaypointPath path, string assetPath, out string message)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { message = "Rebuild in Edit Mode."; return false; }
            return WaypointPathMaskBaker.Bake(path.gameObject.scene, out message);
        }

        public static bool IsAllowedGround(WaypointPath path, Collider collider)
        {
            return collider && collider.enabled && collider.gameObject.activeInHierarchy && !collider.isTrigger &&
                collider.gameObject.scene == path.gameObject.scene &&
                (path.GroundLayers.value & (1 << collider.gameObject.layer)) != 0 &&
                !collider.GetComponentInParent<WaypointPath>();
        }

        public static bool TrySampleCenterline(IReadOnlyList<Vector3> input, float radius, float spacing, out List<Vector3> samples, out string error, float rounding = 1, ISet<Vector3> junctions = null)
        {
            samples = new List<Vector3>(); error = null;
            if (!Finite(radius) || !Finite(spacing) || radius < 0 || spacing < .05f) { error = "Invalid corner radius or sample spacing (minimum .05m)."; return false; }
            var points = new List<Vector3>();
            foreach (var p in input)
            {
                if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z)) { error = "A point has non-finite coordinates."; return false; }
                if (points.Count == 0 || HorizontalDistance(points[points.Count - 1], p) > PointEpsilon) points.Add(p);
            }
            if (points.Count < 2) { error = "At least two distinct horizontal points are required."; return false; }
            samples.Add(points[0]);
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vector3 a = points[i - 1], b = points[i], c = points[i + 1];
                var incoming = Flat(b - a).normalized; var outgoing = Flat(c - b).normalized;
                if (Vector3.Dot(incoming, outgoing) < -.9f) { error = "Point " + i + " reverses direction; separate or remove this hairpin."; return false; }
                // Keep every shared junction on the actual curve so the other arms meet it.
                float cut = junctions != null && junctions.Contains(b) ? 0 :
                    Mathf.Min(radius, HorizontalDistance(a, b) * .45f, HorizontalDistance(b, c) * .45f) * Mathf.Clamp01(rounding);
                Vector3 start = Vector3.Lerp(b, a, cut / HorizontalDistance(a, b));
                Vector3 end = Vector3.Lerp(b, c, cut / HorizontalDistance(b, c));
                if (!AppendLine(samples, start, spacing)) { error = "Path exceeds the sampling budget. Increase spacing."; return false; }
                int steps = Mathf.Max(1, Mathf.CeilToInt((Vector3.Distance(start, b) + Vector3.Distance(b, end)) / spacing));
                if (samples.Count + steps > MaximumRows) { error = "Path exceeds the sampling budget."; return false; }
                for (int j = 1; j <= steps; j++) { float t = j / (float)steps; AppendDistinct(samples, (1 - t) * (1 - t) * start + 2 * (1 - t) * t * b + t * t * end); }
            }
            if (!AppendLine(samples, points[points.Count - 1], spacing)) { error = "Path exceeds the sampling budget."; return false; }
            return true;
        }

        private static bool AppendLine(List<Vector3> samples, Vector3 end, float spacing)
        {
            var start = samples[samples.Count - 1]; int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / spacing));
            if (samples.Count + n > MaximumRows) return false;
            for (int i = 1; i <= n; i++) AppendDistinct(samples, Vector3.Lerp(start, end, i / (float)n));
            return true;
        }
        private static void AppendDistinct(List<Vector3> samples, Vector3 p)
        { if (HorizontalDistance(samples[samples.Count - 1], p) > PointEpsilon) samples.Add(p); }
        private static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0, p.z);
        private static float HorizontalDistance(Vector3 a, Vector3 b) => Flat(a - b).magnitude;
        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

    }
}
