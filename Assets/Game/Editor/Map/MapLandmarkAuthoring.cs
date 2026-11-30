using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class MapLandmarkAuthoring
    {
        private const string ConveyorJob = "Assets/Game/Art/Watcher/Map/FranksConveyorAnchors.json";

        [Serializable] private sealed class Job
        {
            public string scene;
            public string definition;
            public FloorSpec[] floors;
        }

        [Serializable] private sealed class FloorSpec
        {
            public string id;
            public string illustration;
            public Anchor[] anchors;
        }

        [Serializable] private sealed class Anchor
        {
            public string id;
            public string label;
            public string kind;
            public string mode;
            public string objectId;
            public string otherObjectId;
        }

        [Serializable] private sealed class Report
        {
            public string scene;
            public string definition;
            public Point[] markers;
        }

        [Serializable] private sealed class Point
        {
            public string id, floor, kind, label, source, otherSource, objectId, otherObjectId;
            public float x, y, z;
        }

        [MenuItem("Dark Fantasy/Map/Bake Conveyor Landmarks")]
        public static void BakeConveyor() => Resolve(ConveyorJob, true);

        public static void Run()
        {
            string job = Environment.GetEnvironmentVariable("DARKFANTASY_ATLAS_ANCHORS") ?? ConveyorJob;
            bool apply = Environment.GetEnvironmentVariable("DARKFANTASY_ATLAS_APPLY") == "1";
            Resolve(job, apply, Environment.GetEnvironmentVariable("DARKFANTASY_ATLAS_REPORT"));
        }

        private static void Resolve(string path, bool apply, string reportPath = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake map landmarks in Edit Mode.");

            var job = JsonUtility.FromJson<Job>(File.ReadAllText(path));
            var definition = AssetDatabase.LoadAssetAtPath<MapDefinition>(job.definition);
            if (!definition || !definition.IsValid || job.floors == null || job.floors.Length == 0)
                throw new InvalidDataException("The landmark job needs a valid MapDefinition and at least one floor.");

            var scene = SceneManager.GetSceneByPath(job.scene);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(job.scene, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) throw new InvalidOperationException("Save the level before resolving its landmarks.");

                var floorIds = new HashSet<string>(StringComparer.Ordinal);
                var anchorIds = new HashSet<string>(StringComparer.Ordinal);
                var result = new List<Point>();
                var data = new SerializedObject(definition);
                var floors = data.FindProperty("floors");
                foreach (var spec in job.floors)
                {
                    int index = Array.FindIndex(definition.Floors, floor => floor.Id == spec.id);
                    if (index < 0 || !floorIds.Add(spec.id) || spec.anchors == null)
                        throw new InvalidDataException($"Invalid or duplicate floor: {spec.id}.");

                    var floor = floors.GetArrayElementAtIndex(index);
                    if (!string.IsNullOrWhiteSpace(spec.illustration))
                    {
                        var illustration = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.illustration);
                        if (!illustration || Mathf.Abs((float)illustration.width / illustration.height
                                - definition.WorldBounds.width / definition.WorldBounds.height) > .002f)
                            throw new InvalidDataException($"Expected a world-registered illustration for {spec.id}.");
                        floor.FindPropertyRelative("illustration").objectReferenceValue = illustration;
                    }

                    var points = new List<Vector2>(spec.anchors.Length);
                    var landmarks = floor.FindPropertyRelative("landmarks");
                    landmarks.arraySize = spec.anchors.Length;
                    for (int i = 0; i < spec.anchors.Length; i++)
                    {
                        var anchor = spec.anchors[i];
                        if (string.IsNullOrWhiteSpace(anchor.id) || !anchorIds.Add(anchor.id)
                            || string.IsNullOrWhiteSpace(anchor.label)
                            || !Enum.TryParse(anchor.kind, true, out MapDefinition.LandmarkKind kind)
                            || !Enum.IsDefined(typeof(MapDefinition.LandmarkKind), kind))
                            throw new InvalidDataException($"Invalid or duplicate landmark ID: {anchor.id}.");

                        var primary = FindAnchor(scene, anchor.objectId, anchor.id);
                        Transform secondary = null;
                        Vector3 world;
                        switch (anchor.mode)
                        {
                            case "pivot":
                                world = primary.position;
                                break;
                            case "bounds":
                                world = GeometryCenter(primary);
                                break;
                            case "door":
                                var panels = primary.GetComponentsInChildren<Collider>()
                                    .Where(collider => collider.enabled && !collider.isTrigger).ToArray();
                                if (panels.Length != 1)
                                    throw new InvalidDataException($"Expected one door panel collider at {Hierarchy(primary)}.");
                                world = panels[0].bounds.center;
                                break;
                            case "threshold":
                                secondary = FindAnchor(scene, anchor.otherObjectId, anchor.id);
                                var left = GeometryCenter(primary);
                                var right = GeometryCenter(secondary);
                                float span = Vector2.Distance(new Vector2(left.x, left.z), new Vector2(right.x, right.z));
                                if (span < .3f || span > 8f || Mathf.Abs(left.y - right.y) > 1f)
                                    throw new InvalidDataException($"Unexpected doorway geometry for {anchor.id}.");
                                world = (left + right) * .5f;
                                break;
                            default:
                                throw new InvalidDataException($"Unknown anchor mode for {anchor.id}: {anchor.mode}.");
                        }

                        var point = new Vector2(world.x, world.z);
                        if (definition.FloorAt(world.y) != index || !definition.WorldBounds.Contains(point))
                            throw new InvalidDataException($"Anchor {anchor.id} lies outside floor {spec.id} at {world}.");
                        if (points.Any(other => (point - other).sqrMagnitude < .16f))
                            throw new InvalidDataException($"Anchor {anchor.id} duplicates another point on {spec.id}.");
                        points.Add(point);

                        var landmark = landmarks.GetArrayElementAtIndex(i);
                        landmark.FindPropertyRelative("id").stringValue = anchor.id;
                        landmark.FindPropertyRelative("label").stringValue = anchor.label;
                        landmark.FindPropertyRelative("kind").intValue = (int)kind;
                        landmark.FindPropertyRelative("position").vector2Value = point;
                        result.Add(new Point { id = anchor.id, floor = spec.id, kind = kind.ToString().ToLowerInvariant(),
                            label = anchor.label, x = world.x, y = world.y, z = world.z,
                            source = Hierarchy(primary), otherSource = secondary ? Hierarchy(secondary) : null,
                            objectId = anchor.objectId, otherObjectId = anchor.otherObjectId });
                    }
                }

                if (apply)
                {
                    data.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssetIfDirty(definition);
                }

                if (!string.IsNullOrWhiteSpace(reportPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
                    File.WriteAllText(reportPath, JsonUtility.ToJson(new Report { scene = job.scene,
                        definition = job.definition, markers = result.ToArray() }, true));
                }

                Debug.Log($"[DarkFantasy] {(apply ? "Baked" : "Validated")} {result.Count} atlas landmarks for {job.scene}.");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Transform FindAnchor(Scene scene, string id, string landmark)
        {
            if (id != null && id.StartsWith("/", StringComparison.Ordinal))
            {
                int separator = id.IndexOf('/', 1);
                string rootName = separator < 0 ? id.Substring(1) : id.Substring(1, separator - 1);
                var roots = scene.GetRootGameObjects().Where(root => root.name == rootName).ToArray();
                var relative = roots.Length != 1 ? null : separator < 0 ? roots[0].transform :
                    roots[0].transform.Find(id.Substring(separator + 1));
                if (!relative || !relative.gameObject.activeInHierarchy)
                    throw new InvalidDataException($"Missing or inactive scene anchor for {landmark}: {id}.");
                return relative;
            }

            if (!GlobalObjectId.TryParse(id, out var identifier)
                || GlobalObjectId.GlobalObjectIdentifierToObjectSlow(identifier) is not Transform anchor
                || anchor.gameObject.scene != scene || !anchor.gameObject.activeInHierarchy)
                throw new InvalidDataException($"Missing or inactive scene anchor for {landmark}: {id}.");
            return anchor;
        }

        private static Vector3 GeometryCenter(Transform anchor)
        {
            if (anchor.TryGetComponent<Collider>(out var collider) && collider.enabled)
                return collider.bounds.center;
            if (anchor.TryGetComponent<Renderer>(out var renderer) && renderer.enabled)
                return renderer.bounds.center;
            throw new InvalidDataException($"Expected a live collider or renderer at {Hierarchy(anchor)}.");
        }

        private static string Hierarchy(Transform t) => t.parent ? Hierarchy(t.parent) + "/" + t.name : t.name;
    }
}
