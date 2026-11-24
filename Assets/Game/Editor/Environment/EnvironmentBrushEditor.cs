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
    [CustomEditor(typeof(EnvironmentBrush))]
    public sealed class EnvironmentBrushEditor : Editor
    {
        private const int MaximumCandidates = 2048;
        private const int ClearanceDirections = 8;
        private const string RebuildLabel = "Rebuild environment brush";
        private const string GeneratedName = "Generated environment";

        [MenuItem("Dark Fantasy/Environment/Create Environment Brush")]
        private static void Create()
        {
            var owner = new GameObject("Environment brush");
            Undo.RegisterCreatedObjectUndo(owner, "Create environment brush");
            Undo.AddComponent<EnvironmentBrush>(owner);
            Selection.activeGameObject = owner;
            Debug.Log("[DarkFantasy] Environment brush created. Add prefab assets and surface colliders.", owner);
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var brush = (EnvironmentBrush)target;
            EditorGUILayout.HelpBox(
                "Move the brush to the area to populate. Rebuild places prefabs on the selected surfaces and replaces the generated layer. Place hand-authored objects outside that layer.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(brush)))
            {
                if (GUILayout.Button("Rebuild placement")) TryRebuild(brush);
            }
        }

        private static void TryRebuild(EnvironmentBrush brush)
        {
            try
            {
                int placed = Rebuild(brush);
                Debug.Log($"[DarkFantasy] Environment brush placed {placed} prefab instances.", brush);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[DarkFantasy] Environment brush unchanged: {exception.Message}", brush);
            }
        }

        private void OnSceneGUI()
        {
            var brush = (EnvironmentBrush)target;
            Vector3 centre = brush.transform.position;
            float radius = brush.Radius;

            if (!float.IsFinite(radius) || radius <= 0) return;

            using var colour = new Handles.DrawingScope(new Color(.45f, .8f, .55f));
            Handles.DrawWireDisc(centre, Vector3.up, radius);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                Vector3 edge = centre + Vector3.right * radius;
                EditorGUI.BeginChangeCheck();
                Vector3 handle = Handles.Slider(edge, Vector3.right, HandleUtility.GetHandleSize(edge) * .08f,
                    Handles.DotHandleCap, 0);
                if (EditorGUI.EndChangeCheck())
                {
                    serializedObject.Update();
                    serializedObject.FindProperty("radius").floatValue = Mathf.Max(.1f, handle.x - centre.x);
                    serializedObject.ApplyModifiedProperties();
                }
            }
        }

        internal static int Rebuild(EnvironmentBrush brush)
        {
            if (!brush || EditorUtility.IsPersistent(brush) || EditorApplication.isPlayingOrWillChangePlaymode ||
                !brush.gameObject.scene.IsValid())
                throw new InvalidOperationException("Use an environment brush in an open scene in Edit Mode.");

            Transform oldGroup = brush.Generated;
            if (oldGroup && (oldGroup.parent != brush.transform ||
                (PrefabUtility.IsPartOfPrefabInstance(oldGroup) && !PrefabUtility.IsAddedGameObjectOverride(oldGroup.gameObject))))
                throw new InvalidOperationException("The generated layer must be owned by this scene brush.");

            var placements = Plan(brush);
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(RebuildLabel);

            try
            {
                var group = new GameObject(GeneratedName);
                SceneManager.MoveGameObjectToScene(group, brush.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(group, RebuildLabel);
                Undo.SetTransformParent(group.transform, brush.transform, RebuildLabel);
                foreach (var (prefab, position, yaw) in placements)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
                    if (!instance) throw new InvalidOperationException($"Could not instantiate {prefab.name}.");
                    Undo.RegisterCreatedObjectUndo(instance, RebuildLabel);
                    Undo.RecordObject(instance.transform, RebuildLabel);
                    instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                    PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                }

                if (oldGroup) Undo.DestroyObjectImmediate(oldGroup.gameObject);
                var settings = new SerializedObject(brush);
                settings.FindProperty("generated").objectReferenceValue = group.transform;
                settings.ApplyModifiedProperties();
                Undo.CollapseUndoOperations(undoGroup);
                EditorSceneManager.MarkSceneDirty(brush.gameObject.scene);
                return placements.Count;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                throw;
            }
        }

        private static List<(GameObject prefab, Vector3 position, float yaw)> Plan(EnvironmentBrush brush)
        {
            if (!float.IsFinite(brush.Radius) || brush.Radius < .1f ||
                !float.IsFinite(brush.Density) || brush.Density < 0 ||
                !float.IsFinite(brush.VerticalReach) || brush.VerticalReach < .1f ||
                !float.IsFinite(brush.MaximumSlope) || brush.MaximumSlope < 0 || brush.MaximumSlope > 89 ||
                !float.IsFinite(brush.Clearance) || brush.Clearance < 0)
                throw new InvalidOperationException("Set finite, valid brush dimensions and placement settings.");

            double requested = Math.PI * brush.Radius * brush.Radius * brush.Density;
            if (requested > MaximumCandidates)
                throw new InvalidOperationException($"Use a smaller radius or lower density. A brush can test up to {MaximumCandidates} placements.");

            var prefabs = brush.Prefabs.Where(prefab => prefab).Distinct().ToArray();
            if (prefabs.Length == 0 || prefabs.Any(prefab => !PrefabUtility.IsPartOfPrefabAsset(prefab) ||
                    prefab.transform.parent))
                throw new InvalidOperationException("Assign one or more prefab assets from the Project window.");

            var surfaces = brush.Surfaces.Where(surface => ColliderIsAvailable(brush, surface) && !surface.isTrigger)
                .Distinct().ToArray();
            if (surfaces.Length == 0)
                throw new InvalidOperationException("Assign at least one enabled, non-trigger surface collider from this scene.");

            var roadMasks = new Dictionary<Collider, GroundPathMask>();
            foreach (var surface in surfaces)
            {
                var mask = surface.GetComponentInParent<GroundPathMask>();
                if (mask && mask.isActiveAndEnabled && mask.Mask && !mask.Mask.isReadable)
                    throw new InvalidOperationException($"The road mask for {surface.name} must be readable.");
                roadMasks.Add(surface, mask);
            }

            var boxes = brush.Exclusions.Where(box => ColliderIsAvailable(brush, box)).Distinct().ToArray();
            var result = new List<(GameObject, Vector3, float)>();
            var random = new System.Random(brush.Seed);
            Vector3 centre = brush.transform.position;
            int count = (int)Math.Ceiling(requested);
            float drop = brush.VerticalReach * 2;
            float minUp = Mathf.Cos(brush.MaximumSlope * Mathf.Deg2Rad);
            float clearanceSquared = brush.Clearance * brush.Clearance;
            Physics.SyncTransforms();

            for (int i = 0; i < count; i++)
            {
                Vector2 offset = SampleDisk(brush.Radius, random.NextDouble(), random.NextDouble());
                GameObject prefab = prefabs[random.Next(prefabs.Length)];
                float yaw = (float)(random.NextDouble() * 360);
                Vector3 origin = centre + new Vector3(offset.x, brush.VerticalReach, offset.y);
                if (!TryProject(new Ray(origin, Vector3.down), drop, surfaces, out var hit, out var receiver) ||
                    hit.normal.y < minUp || RoadCovered(roadMasks[receiver], hit.point, brush.Clearance) ||
                    boxes.Any(box => (box.ClosestPoint(hit.point) - hit.point).sqrMagnitude <= clearanceSquared))
                    continue;

                result.Add((prefab, hit.point, yaw));
            }

            return result;
        }

        internal static Vector2 SampleDisk(float radius, double radialSample, double angleSample)
        {
            // The square root keeps equal areas equally likely regardless of distance from the centre.
            float distance = radius * (float)Math.Sqrt(radialSample);
            float angle = (float)(angleSample * Math.PI * 2);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }

        private static bool ColliderIsAvailable(EnvironmentBrush brush, Collider collider)
        {
            return collider && collider.enabled && collider.gameObject.activeInHierarchy &&
                collider.gameObject.scene == brush.gameObject.scene &&
                (!brush.Generated || !collider.transform.IsChildOf(brush.Generated));
        }

        private static bool TryProject(Ray ray, float distance, IReadOnlyList<Collider> surfaces,
            out RaycastHit closestHit, out Collider receiver)
        {
            closestHit = default;
            receiver = null;
            foreach (var surface in surfaces)
            {
                if (surface.Raycast(ray, out var hit, distance) && (!receiver || hit.distance < closestHit.distance))
                {
                    closestHit = hit;
                    receiver = surface;
                }
            }

            return receiver;
        }

        private static bool RoadCovered(GroundPathMask mask, Vector3 position, float clearance)
        {
            if (!mask || !mask.isActiveAndEnabled || !mask.Mask) return false;
            if (MeadowRouteExclusionBuilder.Covered(mask, position)) return true;
            if (clearance <= 0) return false;

            for (int i = 0; i < ClearanceDirections; i++)
            {
                float angle = i * 2 * Mathf.PI / ClearanceDirections;
                var edge = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * clearance;
                if (MeadowRouteExclusionBuilder.Covered(mask, position + edge)) return true;
            }

            return false;
        }
    }
}
