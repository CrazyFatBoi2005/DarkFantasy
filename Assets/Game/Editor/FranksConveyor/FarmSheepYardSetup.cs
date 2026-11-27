using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Hints;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmSheepYardSetup
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string Art = "Assets/Game/Art/FarmSheepIntake/";
        private const string Architecture = "Assets/Game/Art/FranksFarmArchitecture/";

        [MenuItem("Dark Fantasy/Franks Conveyor/Install surface sheep yard additions")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var round = Object.FindAnyObjectByType<FarmSheepRound>();
            var data = new SerializedObject(round);
            if (data.FindProperty("healthyEnclosure").objectReferenceValue)
            {
                UpgradePushGates(round, scene);
                return;
            }

            var ground = (Collider)data.FindProperty("ground").objectReferenceValue;
            var pen = (BoxCollider)data.FindProperty("healthyPen").objectReferenceValue;
            var oldCage = (Transform)data.FindProperty("cage").objectReferenceValue;
            var yard = oldCage.parent;
            var wood = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Old_oak.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Black_iron.mat");
            var gatePrefab = CreateGatePrefab(yard, wood, iron);

            Vector3 OnGround(float x, float z)
            {
                if (!ground.Raycast(new Ray(new Vector3(x, 30f, z), Vector3.down), out var hit, 60f))
                    throw new InvalidOperationException($"Missing yard ground at {x},{z}.");
                return hit.point + Vector3.up * .025f;
            }
            Transform Point(string name, float x, float z) => At(name, yard, OnGround(x, z));

            var pastureGate = Gate("Pasture | timber gate", gatePrefab, yard, OnGround(-17.3f, 72.46f), -90f);
            var healthyGate = Gate("Healthy sheep | timber gate", gatePrefab, yard, OnGround(-24.54f, 79f), 0f);
            Set(data, "pastureGate", pastureGate);
            Set(data, "healthyGate", healthyGate);

            var enclosure = Point("Healthy sheep | enclosure boundary", -23.15f, 84f).gameObject.AddComponent<BoxCollider>();
            enclosure.isTrigger = true;
            enclosure.center = Vector3.up;
            enclosure.size = new Vector3(11.75f, 5f, 10f);
            Set(data, "healthyEnclosure", enclosure);

            pen.transform.position = OnGround(-23.15f, 85.1f) + Vector3.up * .65f;
            pen.size = new Vector3(9.6f, 4f, 5.8f);
            var healthyHint = Signal("farm-sheep-healthy", yard, OnGround(-22.9f, 82.25f), 1.7f);
            Set(data, "healthySignal", healthyHint);
            Set(data, "pastureMouth", Point("Pasture gate | inner approach", -18.45f, 74.05f));
            Set(data, "pastureExit", Point("Pasture gate | outside", -14.85f, 74.05f));
            Set(data, "healthyMouth", Point("Healthy gate | inner approach", -22.9f, 79.7f));
            Set(data, "healthyExit", Point("Healthy gate | pasture side", -22.9f, 76.65f));
            SetArray(data, "pastureWalk", new []
            {
                Point("Pasture walk | west", -26.35f, 74.4f), Point("Pasture walk | middle", -22f, 72f),
                Point("Pasture walk | east", -19.1f, 70.3f), Point("Pasture walk | north", -25.35f, 77.25f),
                Point("Pasture walk | south", -25.4f, 68.1f), Point("Pasture walk | north-east", -19.35f, 77.1f)
            });
            SetArray(data, "healthyWalk", new []
            {
                Point("Healthy walk | west", -26.5f, 84.1f), Point("Healthy walk | north", -23.3f, 87.1f),
                Point("Healthy walk | east", -19.85f, 84.6f), Point("Healthy walk | south", -22.9f, 81.3f)
            });

            var frank = Point("Frank | outside pasture", -15.32f, 78.35f);
            frank.rotation = Quaternion.Euler(0f, 270f, 0f);
            Set(data, "frankYard", frank);
            Set(data, "frankCoachingLook", At("Frank | coaching face aim", frank, frank.position + Vector3.up * 1.62f));

            var cagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "QuarantineCage.prefab");
            if (!cagePrefab)
            {
                var hitBox = oldCage.gameObject.AddComponent<BoxCollider>();
                hitBox.isTrigger = true;
                hitBox.center = new Vector3(0f, .88f, -.17f);
                hitBox.size = new Vector3(2.35f, 1.9f, 1.0f);
                cagePrefab = PrefabUtility.SaveAsPrefabAsset(oldCage.gameObject, Art + "QuarantineCage.prefab");
            }
            if (!cagePrefab) throw new InvalidOperationException("Could not save the existing cage design as a prefab.");
            var slots = data.FindProperty("quarantine");
            slots.arraySize = 3;
            for (int i = 0; i < slots.arraySize; i++)
            {
                var cage = (GameObject)PrefabUtility.InstantiatePrefab(cagePrefab, scene);
                cage.name = i == 0 ? oldCage.name : $"Quarantine | open iron cage {i + 1:00}";
                cage.transform.SetParent(yard, false);
                float x = -22.7f + (i == 1 ? -2.65f : i == 2 ? 2.65f : 0f);
                cage.transform.SetPositionAndRotation(OnGround(x, 64.7f), Quaternion.identity);
                var slot = slots.GetArrayElementAtIndex(i);
                var door = cage.transform.Find("Quarantine door hinge");
                var seat = cage.transform.Find("Sheep seat");
                var volume = cage.GetComponent<BoxCollider>();
                Set(slot, "opening", cage.transform);
                Set(slot, "door", door);
                Set(slot, "seat", seat);
                Set(slot, "interactionVolume", volume);
                Set(slot, "signal", Signal($"farm-sheep-quarantine-{i + 1}", yard, OnGround(x, 65.45f), .95f));
                if (i == 0)
                {
                    Set(data, "cage", cage.transform);
                    Set(data, "cageDoor", door);
                    Set(data, "cageSeat", seat);
                }
            }
            Object.DestroyImmediate(oldCage.gameObject);

            var sheepPrefab = CreateSheepPrefab(scene, wood);
            var animals = data.FindProperty("animals");
            var original = Enumerable.Range(0, animals.arraySize)
                .Select(i => (FarmSheepActor)animals.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            var starts = new[]
            {
                new Vector2(-21.8f, 74f), new Vector2(-24.8f, 69.25f), new Vector2(-25.9f, 75.8f),
                new Vector2(-20.7f, 69.9f), new Vector2(-26.9f, 71.7f), new Vector2(-21.5f, 77f)
            };
            var eyeMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Sheep/GaitV4/SheepV4HumanEyes.mat");
            animals.arraySize = starts.Length;
            for (int i = 0; i < starts.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(sheepPrefab, scene);
                instance.name = $"Intake sheep {i + 1:00}";
                instance.transform.SetParent(yard, false);
                instance.transform.SetPositionAndRotation(OnGround(starts[i].x, starts[i].y), Quaternion.Euler(0f, 90f + i * 53f, 0f));
                var actor = instance.GetComponent<FarmSheepActor>();
                if (i == 1)
                {
                    var appearance = new SerializedObject(actor);
                    Set(appearance, "humanEyes", eyeMaterial);
                    appearance.ApplyModifiedPropertiesWithoutUndo();
                }
                animals.GetArrayElementAtIndex(i).objectReferenceValue = actor;
            }
            foreach (var former in original) Object.DestroyImmediate(former.gameObject);

            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the sheep yard.");
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Surface sheep yard updated: six networked sheep, two gates and three quarantine cages.");
        }

        private static GameObject CreateSheepPrefab(Scene scene, Material rope)
        {
            const string path = Art + "FarmIntakeSheep.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset) return asset;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab");
            var sheep = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            try
            {
                var wander = sheep.GetComponent<DarkFantasy.Tests.SheepWanderAgent>();
                var skin = (Renderer)new SerializedObject(wander).FindProperty("wool").objectReferenceValue;
                Object.DestroyImmediate(wander);
                Object.DestroyImmediate(sheep.GetComponent<Rigidbody>());
                sheep.AddComponent<NetworkObject>();
                sheep.AddComponent<NetworkTransform>();
                var actor = sheep.AddComponent<FarmSheepActor>();
                var head = sheep.GetComponentsInChildren<Transform>(true)
                    .Single(t => string.Equals(t.name, "head", StringComparison.OrdinalIgnoreCase));
                actor.Configure(head, sheep.GetComponentInChildren<Animator>(), skin, null, rope);
                return PrefabUtility.SaveAsPrefabAsset(sheep, path);
            }
            finally { Object.DestroyImmediate(sheep); }
        }

        private static void UpgradePushGates(FarmSheepRound round, Scene scene)
        {
            var pasture = GameObject.Find("Pasture | timber gate");
            var healthy = GameObject.Find("Healthy sheep | timber gate");
            var data = new SerializedObject(round);
            var frank = (Transform)data.FindProperty("frankYard").objectReferenceValue;
            bool PruneOldOverrides(GameObject gate)
            {
                var overrides = PrefabUtility.GetPropertyModifications(gate);
                if (overrides == null || overrides.All(m => m.target)) return false;
                PrefabUtility.SetPropertyModifications(gate, overrides.Where(m => m.target).ToArray());
                return true;
            }
            if (pasture.GetComponent<FarmPushGate>() && healthy.GetComponent<FarmPushGate>() &&
                data.FindProperty("pastureGate").objectReferenceValue &&
                data.FindProperty("healthyGate").objectReferenceValue && frank.name == "Frank | outside pasture")
            {
                if (PruneOldOverrides(pasture) | PruneOldOverrides(healthy)) EditorSceneManager.SaveScene(scene);
                return;
            }
            var wood = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Old_oak.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Black_iron.mat");
            CreateGatePrefab(pasture.transform.parent, wood, iron);
            PruneOldOverrides(pasture);
            PruneOldOverrides(healthy);
            data.Update();
            Set(data, "pastureGate", pasture.GetComponent<FarmPushGate>());
            Set(data, "healthyGate", healthy.GetComponent<FarmPushGate>());
            var ground = (Collider)data.FindProperty("ground").objectReferenceValue;
            if (!ground.Raycast(new Ray(new Vector3(-15.32f, 30f, 78.35f), Vector3.down), out var hit, 60f))
                throw new InvalidOperationException("Frank's coaching position outside the pasture has no ground.");
            frank.name = "Frank | outside pasture";
            frank.SetPositionAndRotation(hit.point + Vector3.up * .025f, Quaternion.Euler(0f, 270f, 0f));
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the updated gates.");
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Installed two double push gates and moved Frank outside the pasture.");
        }

        private static GameObject CreateGatePrefab(Transform parent, Material wood, Material iron)
        {
            const string path = Art + "FarmTimberGate.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset && asset.GetComponent<FarmPushGate>()) return asset;
            var root = asset ? PrefabUtility.LoadPrefabContents(path) : At("Farm timber gate", parent, Vector3.zero).gameObject;
            try
            {
                if (root.TryGetComponent<DoorInteract>(out var old)) Object.DestroyImmediate(old);
                if (root.TryGetComponent<ConveyorInteraction>(out var interaction)) Object.DestroyImmediate(interaction);
                if (root.TryGetComponent<BoxCollider>(out var oldLeaf)) Object.DestroyImmediate(oldLeaf);
                foreach (var child in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                const float width = 3.18f;
                const float half = width * .5f;
                var left = At("Left leaf", root.transform, root.transform.position);
                var right = At("Right leaf", root.transform, root.transform.TransformPoint(Vector3.right * width));
                foreach (var leaf in new[] { left, right })
                {
                    float side = leaf == left ? 1f : -1f;
                    var box = leaf.gameObject.AddComponent<BoxCollider>();
                    box.center = new Vector3(side * half * .5f, .64f, 0f);
                    box.size = new Vector3(half - .045f, 1.28f, .15f);
                    Board(leaf, "Hinge stile", new Vector3(side * .08f, .64f, 0f), new Vector3(.16f, 1.28f, .16f), wood);
                    Board(leaf, "Centre stile", new Vector3(side * (half - .085f), .64f, 0f), new Vector3(.14f, 1.28f, .16f), wood);
                    foreach (float y in new[] { .27f, .64f, 1.08f })
                        Board(leaf, "Oak rail", new Vector3(side * half * .5f, y, 0f), new Vector3(half - .07f, .13f, .12f), wood);
                    Board(leaf, "Diagonal brace", new Vector3(side * half * .5f, .67f, .075f), new Vector3(1.59f, .11f, .09f), wood)
                        .localRotation = Quaternion.Euler(0f, 0f, 29f * side);
                    foreach (float y in new[] { .25f, 1.0f })
                        Board(leaf, "Iron hinge strap", new Vector3(side * .14f, y, .085f), new Vector3(.28f, .063f, .045f), iron);
                }
                root.AddComponent<FarmPushGate>().Configure(left, right, width);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (asset) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        private static FarmPushGate Gate(string name, GameObject prefab, Transform yard, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, yard);
            go.name = name;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go.GetComponent<FarmPushGate>();
        }

        private static Transform At(string name, Transform parent, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = position;
            return t;
        }

        private static Transform Board(Transform parent, string name, Vector3 local, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        private static HintSignal Signal(string id, Transform parent, Vector3 position, float scale)
        {
            var signal = HintSignal.Create(id, id, position, parent: parent);
            signal.transform.localScale = new Vector3(scale, 1f, scale);
            return signal;
        }

        private static void SetArray(SerializedObject data, string name, Transform[] items)
        {
            var property = data.FindProperty(name);
            property.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static void Set(SerializedObject so, string name, Object value)
            => so.FindProperty(name).objectReferenceValue = value;

        private static void Set(SerializedProperty parent, string name, Object value)
            => parent.FindPropertyRelative(name).objectReferenceValue = value;
    }
}
