using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    internal sealed class RoutePointEditor
    {
        private Transform selected;

        public void DrawControls(Component route, IReadOnlyList<Transform> main, IReadOnlyList<RouteBranch> branches,
            Vector3 direction, float spacing, bool fence)
        {
            var points = EnumeratePoints(main, branches).ToArray();
            int index = Array.FindIndex(points, entry => selected && entry.point == selected);
            if (points.Length > 0)
            {
                index = EditorGUILayout.Popup("Selected point", Mathf.Max(index, 0), points.Select(entry =>
                    entry.branch < 0 ? $"Main / {entry.index + 1}" : $"Branch {entry.branch + 1} / {entry.index + 1}").ToArray());
                selected = points[index].point;
            }

            int branchIndex = index < 0 ? -1 : points[index].branch;
            using (new EditorGUILayout.HorizontalScope())
            {
                string appendLabel = branchIndex < 0 ? "Append to main" : $"Append to branch {branchIndex + 1}";
                if (GUILayout.Button(appendLabel))
                    selected = Append(route, main, branchIndex < 0 ? null : branches[branchIndex], branchIndex,
                        direction, spacing, fence);
                using (new EditorGUI.DisabledScope(!selected || !selected.IsChildOf(route.transform)))
                    if (GUILayout.Button("Start branch here"))
                        selected = StartBranch(route, main, branches, selected, direction, spacing, fence);
            }

            bool anchorsBranch = selected && branches.Any(branch => branch.Anchor == selected || branch.EndAnchor == selected);
            using (new EditorGUI.DisabledScope(index < 0 || anchorsBranch))
                if (GUILayout.Button(new GUIContent("Remove selected",
                    anchorsBranch ? "Remove the dependent branch first." : "Remove this route point.")))
                {
                    Remove(route, branchIndex, points[index].index);
                    selected = null;
                }
            if (GUI.changed) SceneView.RepaintAll();
        }

        public void DrawHandles(IReadOnlyList<Transform> main, IReadOnlyList<RouteBranch> branches, Action repaint)
        {
            using var drawing = new Handles.DrawingScope(new Color(.95f, .78f, .32f));
            var anchors = new HashSet<Transform>(branches.SelectMany(branch => new[] { branch.Anchor, branch.EndAnchor }));
            foreach (var entry in EnumeratePoints(main, branches))
            {
                var point = entry.point;
                if (!point) continue;

                bool junction = anchors.Contains(point);
                string label = entry.branch < 0 ? $"Main {entry.index + 1}" : $"Branch {entry.branch + 1}.{entry.index + 1}";
                Handles.Label(point.position + Vector3.up * .25f, junction ? label + " (junction)" : label);
                if (selected != point)
                {
                    float size = HandleUtility.GetHandleSize(point.position) * .075f;
                    if (Handles.Button(point.position, Quaternion.identity, size, size * 1.2f, Handles.DotHandleCap))
                    {
                        selected = point;
                        repaint();
                    }
                    continue;
                }

                EditorGUI.BeginChangeCheck();
                var position = Handles.PositionHandle(point.position, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(point, "Move route point");
                    point.position = position;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(point);
                }
            }
        }

        private static IEnumerable<(Transform point, int branch, int index)> EnumeratePoints(
            IReadOnlyList<Transform> main, IReadOnlyList<RouteBranch> branches)
        {
            for (int i = 0; i < main.Count; i++) yield return (main[i], -1, i);
            for (int b = 0; b < branches.Count; b++)
                for (int i = 0; i < branches[b].Points.Count; i++)
                    yield return (branches[b].Points[i], b, i);
        }

        internal static Transform Append(Component route, IReadOnlyList<Transform> main, RouteBranch branch,
            int branchIndex, Vector3 direction, float spacing, bool fence)
        {
            var points = branch?.Points ?? main;
            var origin = points.LastOrDefault();
            var previous = points.Count > 1 ? points[points.Count - 2] : branch?.Anchor;
            if (origin && previous)
            {
                Vector3 delta = origin.position - previous.position;
                if (delta.sqrMagnitude > .01f) direction = delta.normalized;
            }

            var serialized = new SerializedObject(route);
            var list = FindPoints(serialized, branchIndex);
            var position = origin ? origin.position + direction * spacing : route.transform.position;
            string name = branchIndex < 0 ? $"Point {list.arraySize}" : $"Branch {branchIndex + 1} Point {list.arraySize + 1}";
            return AddPoint(route, serialized, list, position, name, fence, "Append route point");
        }

        internal static Transform StartBranch(Component route, IReadOnlyList<Transform> main,
            IReadOnlyList<RouteBranch> existing, Transform anchor, Vector3 direction, float spacing, bool fence)
        {
            var headings = new List<float>();
            CollectHeadings(main, anchor, headings);
            foreach (var branch in existing)
            {
                if (branch.Anchor == anchor && branch.Points.Count > 0) AddHeading(anchor, branch.Points[0], headings);
                if (branch.Points.Count > 0 && branch.Points[0] == anchor) AddHeading(anchor, branch.Anchor, headings);
                if (branch.EndAnchor == anchor) AddHeading(anchor, branch.Points.LastOrDefault(), headings);
                if (branch.Points.LastOrDefault() == anchor) AddHeading(anchor, branch.EndAnchor, headings);
                CollectHeadings(branch.Points, anchor, headings);
            }

            if (headings.Count > 0)
            {
                headings.Sort();
                float heading = headings[0] + 90;
                float widestGap = 0;
                for (int i = 0; headings.Count > 1 && i < headings.Count; i++)
                {
                    float next = i + 1 < headings.Count ? headings[i + 1] : headings[0] + 360;
                    float gap = next - headings[i];
                    if (gap <= widestGap) continue;
                    widestGap = gap;
                    heading = headings[i] + gap * .5f;
                }
                direction = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            }

            var serialized = new SerializedObject(route);
            var branches = serialized.FindProperty("branches");
            int index = branches.arraySize++;
            var entry = branches.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("anchor").objectReferenceValue = anchor;
            var endAnchor = entry.FindPropertyRelative("endAnchor");
            if (endAnchor != null)
            {
                endAnchor.objectReferenceValue = null;
                entry.FindPropertyRelative("preserveSourceCurve").boolValue = false;
            }
            var points = entry.FindPropertyRelative("points");
            points.ClearArray();
            return AddPoint(route, serialized, points, anchor.position + direction * spacing,
                $"Branch {index + 1} Point 1", fence, "Start route branch");
        }

        private static void CollectHeadings(IReadOnlyList<Transform> points, Transform anchor, List<float> headings)
        {
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] != anchor) continue;
                if (i > 0) AddHeading(anchor, points[i - 1], headings);
                if (i + 1 < points.Count) AddHeading(anchor, points[i + 1], headings);
            }
        }

        private static void AddHeading(Transform anchor, Transform neighbor, List<float> headings)
        {
            if (!neighbor) return;
            var delta = neighbor.position - anchor.position;
            if (new Vector2(delta.x, delta.z).sqrMagnitude > .0001f)
                headings.Add(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
        }

        private static Transform AddPoint(Component route, SerializedObject serialized, SerializedProperty list,
            Vector3 position, string name, bool fence, string undoLabel)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoLabel);
            var point = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(point, route.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(point, undoLabel);
            Undo.SetTransformParent(point.transform, route.transform, undoLabel);
            var transform = point.transform;
            Undo.RecordObject(transform, undoLabel);
            transform.SetPositionAndRotation(position, route.transform.rotation);
            if (fence) Undo.AddComponent<FencePoint>(point);
            int index = list.arraySize++;
            list.GetArrayElementAtIndex(index).objectReferenceValue = transform;
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return transform;
        }

        internal static void Remove(Component route, int branch, int index)
        {
            var serialized = new SerializedObject(route);
            var list = FindPoints(serialized, branch);
            var element = list.GetArrayElementAtIndex(index);
            var point = element.objectReferenceValue as Transform;
            var branches = serialized.FindProperty("branches");
            if (point)
                for (int i = 0; i < branches.arraySize; i++)
                {
                    var entry = branches.GetArrayElementAtIndex(i);
                    if (entry.FindPropertyRelative("anchor").objectReferenceValue == point ||
                        entry.FindPropertyRelative("endAnchor")?.objectReferenceValue == point)
                        return;
                }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Remove route point");
            if (branch >= 0 && list.arraySize == 1)
                branches.DeleteArrayElementAtIndex(branch);
            else
            {
                element.objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(index);
            }

            var curveJunctions = serialized.FindProperty("curveJunctions");
            if (curveJunctions != null && point)
                for (int i = curveJunctions.arraySize - 1; i >= 0; i--)
                {
                    var junction = curveJunctions.GetArrayElementAtIndex(i);
                    if (junction.objectReferenceValue != point) continue;
                    junction.objectReferenceValue = null;
                    curveJunctions.DeleteArrayElementAtIndex(i);
                }

            serialized.ApplyModifiedProperties();
            if (point && point.parent == route.transform &&
                (!PrefabUtility.IsPartOfPrefabInstance(point.gameObject) || PrefabUtility.IsAddedGameObjectOverride(point.gameObject)))
                Undo.DestroyObjectImmediate(point.gameObject);
            Undo.CollapseUndoOperations(group);
        }

        private static SerializedProperty FindPoints(SerializedObject serialized, int branch)
        {
            return branch < 0 ? serialized.FindProperty("points") : serialized.FindProperty("branches")
                .GetArrayElementAtIndex(branch).FindPropertyRelative("points");
        }
    }
}
