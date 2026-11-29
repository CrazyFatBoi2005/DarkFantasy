using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private sealed class Materials
        {
            public readonly Material Rock = Load<Material>(MineArt + "Ash shale.mat");
            public readonly Material Floor = Load<Material>(MineArt + "Packed floor shale.mat");
            public readonly Material Wood = Load<Material>(MineArt + "Soot-dark mine oak.mat");
            public readonly Material Iron = Load<Material>(FarmArt + "Black_iron.mat");
            public readonly Material Glow = Load<Material>("Assets/Game/Materials/Ember.mat");
            public readonly Material Brass = Load<Material>(FarmArt + "Brass.mat");
            public Materials(bool localFittings = false)
            {
                if (!localFittings) return;
                Rock = Surface64(Rock); Floor = Surface64(Floor); Wood = Surface64(Wood);
                Iron = Surface64(Iron); Glow = Surface64(Glow); Brass = Surface64(Brass);
            }
            public readonly TMP_FontAsset Font = Load<TMP_FontAsset>(ConveyorArt + "ConveyorLabels.asset");
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidOperationException("Missing straight dock asset: " + path);
            return asset;
        }

        private static Transform Require(Transform parent, string path)
        {
            var transform = parent.Find(path);
            if (!transform) throw new InvalidOperationException("Missing original lower bunker object: " + path);
            return transform;
        }

        private static void Retire(Transform root)
        {
            if (!root.gameObject.activeSelf) return;
            Undo.RecordObject(root.gameObject, UndoName);
            root.gameObject.SetActive(false);
        }

        private static Transform Group(Transform parent, string name, Vector3 position = default, float yaw = 0)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            return transform;
        }

        private static Transform PlacePrefab(GameObject prefab, Transform parent, Vector3 position)
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            copy.transform.localPosition = position;
            return copy.transform;
        }

        private static Transform Block(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            bool collision = true) => Primitive(parent, name, PrimitiveType.Cube, position, size, material, collision);

        private static Transform Primitive(Transform parent, string name, PrimitiveType shape, Vector3 position,
            Vector3 size, Material material, bool collision)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            var transform = go.transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) Object.DestroyImmediate(go.GetComponent<Collider>());
            return transform;
        }

        private static void Deck(Transform parent, string name, float xMin, float xMax, float zMin, float zMax, Material material)
        {
            var deck = Group(parent, name);
            var collider = deck.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3((xMin + xMax) / 2, -.20f, (zMin + zMax) / 2);
            collider.size = new Vector3(xMax - xMin, .40f, zMax - zMin);
            int rows = Mathf.CeilToInt((zMax - zMin) / 1.08f);
            int columns = Mathf.CeilToInt((xMax - xMin) / 2.28f);
            for (int row = 0; row < rows; row++)
            {
                float z0 = Mathf.Lerp(zMin, zMax, row / (float)rows);
                float z1 = Mathf.Lerp(zMin, zMax, (row + 1f) / rows);
                for (int column = 0; column < columns; column++)
                {
                    float offset = row % 2 * .40f;
                    float x0 = Mathf.Lerp(xMin, xMax, Mathf.Clamp01((column - offset) / columns));
                    float x1 = Mathf.Lerp(xMin, xMax, column == columns - 1 ? 1f : (column + 1f - offset) / columns);
                    Block(deck, "Fitted shale flag", new Vector3((x0 + x1) / 2, -.195f, (z0 + z1) / 2),
                        new Vector3(x1 - x0 - .012f, .39f, z1 - z0 - .012f), material, false);
                }
            }
        }

        private static void RailBetween(Transform parent, Vector3 a, Vector3 b, Materials m, Modules modules)
        {
            float length = Vector3.Distance(a, b);
            int count = Mathf.CeilToInt(length / 1.34f);
            float yaw = Mathf.Atan2(a.z - b.z, b.x - a.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                var section = PlacePrefab(modules.Rail, parent, Vector3.Lerp(a, b, i / (float)count));
                section.localRotation = Quaternion.Euler(0, yaw, 0);
                section.localScale = new Vector3(length / count, 1, 1);
            }
            Block(parent, "Terminal oak post", b + Vector3.up * .58f, new Vector3(.18f, 1.16f, .18f), m.Wood);
        }

        private static TMP_Text Label(Transform parent, string name, string text, Vector3 position, float yaw, float size, Materials m)
        {
            var textMesh = Group(parent, name, position, yaw).gameObject.AddComponent<TextMeshPro>();
            textMesh.font = m.Font;
            textMesh.text = text;
            textMesh.fontSize = size;
            textMesh.alignment = TextAlignmentOptions.Center;
            textMesh.textWrappingMode = TextWrappingModes.NoWrap;
            textMesh.rectTransform.sizeDelta = new Vector2(4, 1.4f);
            textMesh.color = new Color(.83f, .74f, .60f);
            return textMesh;
        }

        private static void Move(Transform transform, Vector3 position, Quaternion rotation)
        {
            Undo.RecordObject(transform, UndoName);
            transform.SetPositionAndRotation(position, rotation);
        }

        private static Transform[] ReadTransforms(SerializedObject sorting, string field)
        {
            var property = sorting.FindProperty(field);
            if (property == null || property.arraySize != 5)
                throw new InvalidOperationException("Expected five sorting references at " + field);
            return Enumerable.Range(0, property.arraySize).Select(i => property.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray();
        }

        private static void BindArray(SerializedObject sorting, string field, Transform[] markers)
        {
            var property = sorting.FindProperty(field);
            if (property == null) throw new InvalidOperationException("Missing conveyor integration field: " + field);
            property.arraySize = markers.Length;
            for (int i = 0; i < markers.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = markers[i];
        }

        private static void BindTransform(SerializedObject sorting, string field, Transform target)
        {
            var property = sorting.FindProperty(field);
            if (property == null) throw new InvalidOperationException("Missing conveyor integration field: " + field);
            property.objectReferenceValue = target;
        }

        private static void MoveWorkDeckSupport(Scene scene, Transform bunker)
        {
            var returns = scene.GetRootGameObjects().Single(go => go.name == "Thread return routes").transform;
            var support = Require(returns, "Thread return | Lower bunker/Return supports/04 | Work deck");
            Move(support, bunker.TransformPoint(new Vector3(18.8f, .35f, 46.5f)), support.rotation);
        }

        private static void ValidateClearance(Transform layout, Transform markers)
        {
            Physics.SyncTransforms();
            var physics = layout.gameObject.scene.GetPhysicsScene();
            var probes = new Collider[24];
            var spots = markers.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Slot ", StringComparison.Ordinal) ||
                t.name.EndsWith(" Ready", StringComparison.Ordinal) || t.name is "Inspection Entrance" or "Service Latch Approach" or "Carry Return");
            foreach (var spot in spots)
            {
                bool grounded = physics.Raycast(spot.position + Vector3.up * .32f, Vector3.down, out var floor,
                    .48f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                int count = physics.OverlapCapsule(spot.position + Vector3.up * .41f, spot.position + Vector3.up * 1.29f,
                    .345f, probes, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (!grounded || Mathf.Abs(floor.point.y - spot.position.y) > .12f || count != 0)
                    Debug.LogWarning($"[DarkFantasy] Check clearance at {spot.parent.name}/{spot.name}. Authored point {spot.position:F2}, nearby colliders: {count}.", spot);
            }
        }
    }
}
