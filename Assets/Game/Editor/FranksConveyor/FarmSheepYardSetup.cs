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
            if (data.FindProperty("pastureGate").objectReferenceValue) return;

            var ground = (Collider)data.FindProperty("ground").objectReferenceValue;
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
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

            var pastureGate = Gate("Pasture | timber gate", gatePrefab, yard, OnGround(-17.3f, 72.46f), -90f, level);
            var healthyGate = Gate("Healthy sheep | timber gate", gatePrefab, yard, OnGround(-24.54f, 79f), 0f, level);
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

            var frank = Point("Frank | pasture coaching mark", -19.9f, 77.8f);
            frank.rotation = Quaternion.Euler(0f, 207f, 0f);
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

        private static GameObject CreateGatePrefab(Transform parent, Material wood, Material iron)
        {
            const string path = Art + "FarmTimberGate.prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset) return asset;
            var hinge = At("Farm timber gate", parent, Vector3.zero);
            try
            {
                var door = hinge.gameObject.AddComponent<DoorInteract>();
                door.Configure(97f);
                hinge.gameObject.AddComponent<ConveyorInteraction>().Configure(FarmAction.Door, "gate", null);
                var leaf = hinge.gameObject.AddComponent<BoxCollider>();
                leaf.center = new Vector3(1.59f, .67f, 0f);
                leaf.size = new Vector3(3.18f, 1.28f, .17f);
                Board(hinge, "Hinge stile", new Vector3(.12f, .68f, 0f), new Vector3(.19f, 1.3f, .16f), wood);
                Board(hinge, "Latch stile", new Vector3(3.08f, .68f, 0f), new Vector3(.19f, 1.3f, .16f), wood);
                foreach (float height in new[] { .28f, .68f, 1.11f })
                    Board(hinge, "Oak rail", new Vector3(1.59f, height, 0f), new Vector3(3.11f, .15f, .12f), wood);
                Board(hinge, "Diagonal brace", new Vector3(1.59f, .7f, .079f), new Vector3(3.12f, .13f, .09f), wood)
                    .localRotation = Quaternion.Euler(0f, 0f, 16f);
                foreach (float z in new[] { -.09f, .09f })
                    Board(hinge, "Iron latch", new Vector3(3.02f, .86f, z), new Vector3(.29f, .065f, .06f), iron);
                return PrefabUtility.SaveAsPrefabAsset(hinge.gameObject, path);
            }
            finally { Object.DestroyImmediate(hinge.gameObject); }
        }

        private static DoorInteract Gate(string name, GameObject prefab, Transform yard, Vector3 position, float yaw, ConveyorLevel level)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, yard);
            go.name = name;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var data = new SerializedObject(go.GetComponent<ConveyorInteraction>());
            Set(data, "level", level);
            data.ApplyModifiedPropertiesWithoutUndo();
            return go.GetComponent<DoorInteract>();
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
