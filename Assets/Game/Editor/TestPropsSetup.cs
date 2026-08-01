using DarkFantasy.Items;
using DarkFantasy.Knowledge;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Throwaway props on the floor in front of the Player, so B4's hands have something to grab
    /// that is not the torch. Three of them on purpose: two one-handed ones to prove any prop
    /// works without code, and one marked two-handed to show the refusal path out loud instead of
    /// letting it hang off a single wrist.
    ///
    /// Plain scene objects, NOT prefabs. A prefab earns its keep when something is reused; these
    /// exist to be picked up once and judged. Delete the TestProps object and they are gone.
    ///
    /// Idempotent like everything under Dark Fantasy/*: re-running moves nothing that already
    /// exists, so a prop you dragged somewhere better stays where you put it.
    /// </summary>
    public static class TestPropsSetup
    {
        private const string PlayerName = "Player";
        private const string ContainerName = "TestProps";
        private const string DefinitionFolder = "Assets/Game/Items";

        private struct Prop
        {
            public string Name;
            public PrimitiveType Shape;
            public Vector3 Size;
            public int Hands;

            /// <summary>Metres to the player's right, and forward, from the spawn point.</summary>
            public Vector2 Offset;

            /// <summary>Stance the arm takes while carrying this, degrees on the spring's swing
            /// axis. Different per prop on purpose: three props carried three ways is the whole
            /// point of a test set.</summary>
            public float ShoulderShift;

            public float ForearmShift;
        }

        private static readonly Prop[] Props =
        {
            new Prop
            {
                // Carried back at the side, the way you hold a stick you are not using.
                Name = "Item_Bone", Shape = PrimitiveType.Capsule,
                Size = new Vector3(0.05f, 0.16f, 0.05f), Hands = 1, Offset = new Vector2(-0.5f, 1.4f),
                ShoulderShift = 15f,
            },
            new Prop
            {
                // Held a little out front, the way you carry something you must not spill.
                Name = "Item_Cup", Shape = PrimitiveType.Cube,
                Size = new Vector3(0.11f, 0.13f, 0.11f), Hands = 1, Offset = new Vector2(0.5f, 1.5f),
                ShoulderShift = -15f,
            },
            new Prop
            {
                // Refused by ItemHands until the left socket exists — B4 slice 2.
                Name = "Item_Crate", Shape = PrimitiveType.Cube,
                Size = new Vector3(0.45f, 0.45f, 0.45f), Hands = 2, Offset = new Vector2(0f, 2.2f),
            },
        };

        [MenuItem("Dark Fantasy/Drop Test Props")]
        public static void Build()
        {
            GameObject player = GameObject.Find(PlayerName);
            if (player == null)
            {
                Debug.LogError("Test props: no 'Player' object in the scene.");
                return;
            }

            GameObject container = GameObject.Find(ContainerName);
            if (container == null)
            {
                container = new GameObject(ContainerName);
                Undo.RegisterCreatedObjectUndo(container, "Drop Test Props");
            }

            Transform origin = player.transform;
            int made = 0;

            foreach (Prop prop in Props)
            {
                Transform existing = container.transform.Find(prop.Name);
                if (existing != null)
                {
                    // Where you dragged it stays yours; the stance numbers are this table's, so
                    // re-running after tuning them actually retunes the props already down there.
                    ApplyStance(existing.GetComponent<HeldItem>(), prop);
                    continue;
                }

                Build(prop, container.transform, origin);
                made++;
            }

            EditorUtility.SetDirty(container);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(player.scene);
            Debug.Log($"Test props: {made} new, {Props.Length - made} already there. Scene saved.");
        }

        private static void Build(Prop prop, Transform parent, Transform origin)
        {
            // Root at scale one with the shape on a child: a scaled root shears the grip snap when
            // the grip is rotated. Same rule the torch prefab follows.
            var root = new GameObject(prop.Name);
            Undo.RegisterCreatedObjectUndo(root, "Drop Test Props");
            root.transform.SetParent(parent, false);
            root.transform.position = FloorSpot(origin, prop);

            GameObject shape = GameObject.CreatePrimitive(prop.Shape);
            shape.name = "Mesh";
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(root.transform, false);
            shape.transform.localScale = prop.Size;

            var grip = new GameObject("Grip");
            grip.transform.SetParent(root.transform, false);

            BoxCollider box = root.AddComponent<BoxCollider>();
            // A capsule primitive is two units tall, a cube one — the collider has to follow the
            // shape it is standing in for, not the scale vector.
            float height = prop.Shape == PrimitiveType.Capsule ? prop.Size.y * 2f : prop.Size.y;
            box.size = new Vector3(prop.Size.x, height, prop.Size.z);

            root.AddComponent<Rigidbody>();

            var item = root.AddComponent<HeldItem>();
            var itemSo = new SerializedObject(item);
            itemSo.FindProperty("grip").objectReferenceValue = grip.transform;
            itemSo.FindProperty("handCount").intValue = prop.Hands;
            itemSo.ApplyModifiedPropertiesWithoutUndo();
            ApplyStance(item, prop);

            var identity = root.AddComponent<ItemIdentity>();
            var identitySo = new SerializedObject(identity);
            identitySo.FindProperty("definition").objectReferenceValue = EnsureDefinition(prop.Name);
            identitySo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ApplyStance(HeldItem item, Prop prop)
        {
            if (item == null)
            {
                return;
            }

            var so = new SerializedObject(item);
            so.FindProperty("shoulderShiftDegrees").floatValue = prop.ShoulderShift;
            so.FindProperty("forearmShiftDegrees").floatValue = prop.ForearmShift;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
        }

        /// <summary>
        /// Drop the prop onto whatever floor is under its spot. Spawning at the Player's own Y
        /// would bury a cube in the ground or hang it in the air depending on where the spawn sits
        /// relative to the arena floor, and a prop you cannot see is not a test.
        /// </summary>
        private static Vector3 FloorSpot(Transform origin, Prop prop)
        {
            Vector3 flat = Vector3.ProjectOnPlane(origin.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, flat);
            Vector3 spot = origin.position + right * prop.Offset.x + flat * prop.Offset.y;

            float drop = prop.Shape == PrimitiveType.Capsule ? prop.Size.y : prop.Size.y * 0.5f;
            if (Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f))
            {
                return hit.point + Vector3.up * (drop + 0.02f);
            }

            return spot + Vector3.up * drop;
        }

        private static ItemDefinition EnsureDefinition(string propName)
        {
            // "Item_Bone" -> "Bone": knowledge is tracked per item CLASS, and the class is what the
            // thing is, not what the scene object was called.
            string id = propName.StartsWith("Item_") ? propName.Substring(5) : propName;
            string path = $"{DefinitionFolder}/{id}.asset";

            var existing = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();
            return created;
        }
    }
}
