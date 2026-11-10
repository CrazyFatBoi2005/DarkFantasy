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
        private int selectedPoint;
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
            EditorGUILayout.HelpBox("Move the numbered points, then rebuild the scene’s road texture. No road geometry is generated.", MessageType.Info);
            if (path.Points.Count > 0)
                selectedPoint = EditorGUILayout.IntSlider("Selected point", selectedPoint, 0, path.Points.Count - 1);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Append point")) { AddPoint(path); selectedPoint = path.Points.Count - 1; }
                using (new EditorGUI.DisabledScope(path.Points.Count == 0))
                    if (GUILayout.Button("Remove selected")) RemovePoint(path, selectedPoint);
            }
            if (!string.IsNullOrEmpty(path.LastBuildMessage)) EditorGUILayout.HelpBox(path.LastBuildMessage, MessageType.None);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Rebuild surface mask") && !BuildAndSave(path, "", out var message))
                    Debug.LogWarning("[DarkFantasy] " + message, path);
        }

        private void OnSceneGUI()
        {
            var path = (WaypointPath)target;
            Handles.color = new Color(.9f, .7f, .25f);
            if (path.Points.All(p => p) && TrySampleCenterline(path.Points.Select(p => p.position).ToArray(),
                float.MaxValue, .5f, out var curve, out _, path.Smoothness))
                Handles.DrawAAPolyLine(2, curve.ToArray());
            for (int i = 0; i < path.Points.Count; i++)
            {
                var point = path.Points[i];
                if (!point) continue;
                Handles.Label(point.position + Vector3.up * .15f, i + ": " + point.name);

                EditorGUI.BeginChangeCheck();
                Vector3 position = Handles.PositionHandle(point.position, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(point, "Move path point");
                    point.position = position;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(point);
                    selectedPoint = i;
                    Repaint();
                }
            }
        }

        public static void AddPoint(WaypointPath path)
        {
            var go = new GameObject("Point " + path.Points.Count);
            Undo.RegisterCreatedObjectUndo(go, "Add path point");
            Undo.SetTransformParent(go.transform, path.transform, "Parent path point");
            Vector3 position = path.transform.position;
            if (path.Points.Count > 0 && path.Points[path.Points.Count - 1])
            {
                position = path.Points[path.Points.Count - 1].position + path.transform.forward * 3;
                if (path.Points.Count > 1 && path.Points[path.Points.Count - 2])
                {
                    var delta = path.Points[path.Points.Count - 1].position - path.Points[path.Points.Count - 2].position;
                    if (delta.sqrMagnitude > .01f) position = path.Points[path.Points.Count - 1].position + delta.normalized * 3;
                }
            }
            go.transform.position = position;
            var so = new SerializedObject(path); var list = so.FindProperty("points");
            list.InsertArrayElementAtIndex(list.arraySize); list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = go.transform;
            so.ApplyModifiedProperties();
        }

        public static void RemovePoint(WaypointPath path, int index)
        {
            if (index < 0 || index >= path.Points.Count) return;
            var point = path.Points[index]; var so = new SerializedObject(path); var list = so.FindProperty("points");
            list.GetArrayElementAtIndex(index).objectReferenceValue = null;
            list.DeleteArrayElementAtIndex(index); so.ApplyModifiedProperties();
            if (point && point.parent == path.transform) Undo.DestroyObjectImmediate(point.gameObject);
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

        public static bool TrySampleCenterline(IReadOnlyList<Vector3> input, float radius, float spacing, out List<Vector3> samples, out string error, float rounding = 1)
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
                float cut = Mathf.Min(radius, HorizontalDistance(a, b) * .45f, HorizontalDistance(b, c) * .45f) * Mathf.Clamp01(rounding);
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
