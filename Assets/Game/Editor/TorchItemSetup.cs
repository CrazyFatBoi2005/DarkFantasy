using DarkFantasy.Items;
using DarkFantasy.Knowledge;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Takes the torch out of the skeleton. Until B4 it was a primitive that
    /// <c>PlayerZombieSetup</c> generated INSIDE <c>ItemSocket_R</c> — not an item, just a shape
    /// welded to a bone: it could not be dropped, could not be picked up, and no second prop could
    /// ever follow it. This builds the same torch as a real prefab with a <see cref="HeldItem"/>
    /// on it, gives the Player an <see cref="ItemHands"/>, and starts the scene with the torch
    /// already in the hand so the test arena does not go dark.
    ///
    /// Deliberately does NOT touch the shoulder spring. The scene's right arm rests at -65 degrees
    /// and nothing records how much of that is "carrying a torch" versus "this arm hangs like
    /// that" — the left one needed +75 just to fall out of its T-pose. So the carry pose is a
    /// DELTA on the item, shipped at zero: the arm keeps exactly the pose it has today, and
    /// splitting the number is a decision for whoever tuned it.
    ///
    /// Idempotent like everything under Dark Fantasy/*. Re-running never overwrites the prefab or
    /// the definition asset once they exist — an artist's edits outrank this generator.
    /// </summary>
    public static class TorchItemSetup
    {
        private const string PlayerName = "Player";
        private const string SocketName = "ItemSocket_R";
        private const string LegacyTorchName = "Torch_Held";
        private const string PrefabPath = "Assets/Game/Prefabs/Item_Torch.prefab";
        private const string DefinitionPath = "Assets/Game/Items/Torch.asset";

        /// <summary>Half-height of the torch as a fraction of the rig's leg, the factor the old
        /// generated primitive used. Measured on this rig it comes out at 0.0934 m.</summary>
        private const float TorchHalfHeightFactor = 0.18f;

        /// <summary>Fallback half-height in metres for a scene with no measurable rig — the value
        /// this project's zombie actually produced, so a headless run still builds the same prop.</summary>
        private const float TorchHalfHeightFallback = 0.093441f;

        private const float TorchRadius = 0.035f;

        /// <summary>
        /// Stance the arm settles into while the torch is carried, on top of the scene's tuned
        /// rest. ZERO, and measured to be right rather than left at the default: the scene's rest
        /// pose was tuned with this very torch welded into the hand, so "resting" already IS the
        /// torch-carrying pose — the hand sits 0.32 m in front of the shoulder at shift 0. What
        /// needed a stance was the EMPTY hand, and that lives on ItemHands.
        /// </summary>
        private const float TorchShoulderShift = 0f;

        private const float TorchForearmShift = 0f;

        [MenuItem("Dark Fantasy/Build Torch Item")]
        public static void Build()
        {
            ItemDefinition definition = EnsureDefinition();
            float halfHeight = MeasureHalfHeight();
            GameObject prefab = EnsurePrefab(definition, halfHeight);
            if (prefab == null)
            {
                return;
            }

            WireScene(prefab);
        }

        private static ItemDefinition EnsureDefinition()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ItemDefinition>(DefinitionPath);
            if (existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(created, DefinitionPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Torch item: created {DefinitionPath}.");
            return created;
        }

        /// <summary>
        /// Half-height from the live rig rather than a constant: this corpse is not
        /// human-proportioned, and the old generator sized the torch off the same leg measurement.
        /// A metre typed here would mean something different on the next rig.
        /// </summary>
        private static float MeasureHalfHeight()
        {
            GameObject player = GameObject.Find(PlayerName);
            var animator = player != null ? player.GetComponentInChildren<Animator>() : null;
            var skin = player != null ? player.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (animator == null || skin == null)
            {
                return TorchHalfHeightFallback;
            }

            RigMetrics metrics = RigMetrics.Measure(animator, skin);
            return metrics.IsValid ? metrics.Scaled(TorchHalfHeightFactor) : TorchHalfHeightFallback;
        }

        private static GameObject EnsurePrefab(ItemDefinition definition, float halfHeight)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                return existing;
            }

            // Root stays at scale ONE and the cylinder scale goes on the mesh child. A scaled root
            // with a rotated grip shears the snap (see HeldItemMath's note), and every prop built
            // this way is one less special case later.
            var root = new GameObject("Item_Torch");

            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mesh.name = "Mesh";
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(root.transform, false);
            mesh.transform.localScale = new Vector3(TorchRadius, halfHeight, TorchRadius);

            // Grip at the root's own origin, identity — the primitive it replaces sat exactly on
            // the socket origin, so the torch renders in the hand where it renders today and the
            // migration is invisible. Sliding this down to the shaft's base is an eyeball change
            // for whoever owns the look.
            var grip = new GameObject("Grip");
            grip.transform.SetParent(root.transform, false);

            var lightObject = new GameObject("Torch_Light");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = Vector3.up * (halfHeight * 1.1f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.28f);
            light.intensity = 1.6f;
            light.range = 6f;

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.height = halfHeight * 2f;
            capsule.radius = TorchRadius;

            root.AddComponent<Rigidbody>();

            var item = root.AddComponent<HeldItem>();
            var itemSo = new SerializedObject(item);
            itemSo.FindProperty("grip").objectReferenceValue = grip.transform;
            itemSo.FindProperty("handCount").intValue = 1;
            itemSo.FindProperty("shoulderShiftDegrees").floatValue = TorchShoulderShift;
            itemSo.FindProperty("forearmShiftDegrees").floatValue = TorchForearmShift;
            itemSo.ApplyModifiedPropertiesWithoutUndo();

            var identity = root.AddComponent<ItemIdentity>();
            var identitySo = new SerializedObject(identity);
            identitySo.FindProperty("definition").objectReferenceValue = definition;
            identitySo.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"Torch item: built {PrefabPath} at half-height {halfHeight:F6} m.");
            return saved;
        }

        private static void WireScene(GameObject prefab)
        {
            GameObject player = GameObject.Find(PlayerName);
            if (player == null)
            {
                Debug.LogError("Torch item: no 'Player' object in the scene.");
                return;
            }

            var animator = player.GetComponentInChildren<Animator>();
            Transform hand = animator != null && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.RightHand)
                : null;
            Transform socket = hand != null ? hand.Find(SocketName) : null;
            if (socket == null)
            {
                Debug.LogError("Torch item: no ItemSocket_R — run Dark Fantasy/Possess Player Zombie first.");
                return;
            }

            // The welded primitive goes. Only the generated one by name: a prefab instance parked
            // in the same socket is the thing we are replacing it WITH.
            Transform legacy = socket.Find(LegacyTorchName);
            if (legacy != null && PrefabUtility.GetCorrespondingObjectFromSource(legacy.gameObject) == null)
            {
                Undo.DestroyObjectImmediate(legacy.gameObject);
                Debug.Log("Torch item: removed the welded Torch_Held primitive.");
            }

            HeldItem instance = FindTorchInstance(socket, prefab);
            if (instance == null)
            {
                var spawned = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(spawned, "Build Torch Item");
                spawned.transform.SetParent(socket, false);
                spawned.transform.localPosition = Vector3.zero;
                spawned.transform.localRotation = Quaternion.identity;
                instance = spawned.GetComponent<HeldItem>();
            }

            // An item parked in a hand is HELD, and its physics has to say so in the scene, not
            // only after ItemHands gets a Start() in. The old welded primitive had its collider
            // destroyed and no Rigidbody at all; a live one here puts a thirteenth collider and a
            // loose body inside a skeleton that already carries twelve ragdoll bodies.
            ParkPhysics(instance);

            var hands = player.GetComponent<ItemHands>();
            if (hands == null)
            {
                hands = Undo.AddComponent<ItemHands>(player);
            }

            var handsSo = new SerializedObject(hands);
            handsSo.FindProperty("rightSocket").objectReferenceValue = socket;
            handsSo.FindProperty("rig").objectReferenceValue = player.GetComponent<ProceduralRig>();
            handsSo.FindProperty("lens").objectReferenceValue = player.GetComponentInChildren<Camera>();
            handsSo.FindProperty("startingItem").objectReferenceValue = instance;
            handsSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(player);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
            Debug.Log("Torch item: Player wired — ItemHands on the socket, torch in hand at start.");
        }

        /// <summary>Author the scene state of an item that starts in a hand: kinematic, not
        /// colliding. <see cref="HeldItem.Release"/> turns both back on when it leaves.</summary>
        private static void ParkPhysics(HeldItem item)
        {
            if (item == null)
            {
                return;
            }

            var body = item.GetComponentInChildren<Rigidbody>();
            if (body != null)
            {
                Undo.RecordObject(body, "Build Torch Item");
                body.isKinematic = true;
            }

            foreach (Collider collider in item.GetComponentsInChildren<Collider>(true))
            {
                Undo.RecordObject(collider, "Build Torch Item");
                collider.enabled = false;
            }
        }

        private static HeldItem FindTorchInstance(Transform socket, GameObject prefab)
        {
            foreach (Transform child in socket)
            {
                var item = child.GetComponent<HeldItem>();
                if (item == null)
                {
                    continue;
                }

                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
                if (source == prefab)
                {
                    return item;
                }
            }

            return null;
        }
    }
}
