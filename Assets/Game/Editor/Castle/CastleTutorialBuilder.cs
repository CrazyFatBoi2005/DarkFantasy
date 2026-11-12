using DarkFantasy.Castle;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Adds the greybox castle tutorial to the OPEN hub scene (PortalFloor): four parallel corridors with step
    /// triggers, a meeting hall with the GroupDialogueAnchor marker, the necromancer's orb and the gated exit.
    /// Idempotent (refuses to add twice), undoable, and it never saves the scene.
    /// </summary>
    public static class CastleTutorialBuilder
    {
        public const string RootName = "Castle Tutorial";
        private const string HubSceneName = "PortalFloor";
        private const string TuningFolder = "Assets/Game/Data/Castle";
        private const string TuningPath = TuningFolder + "/CastleTuning.asset";
        private const string StonePrefabPath = "Assets/Game/Prefabs/Item_Stone.prefab";
        // Far from the hall, the lake and the quay of the existing hub.
        private static readonly Vector3 Origin = new Vector3(0f, 0f, 140f);
        // Where HubPortal normally places the team (west of the closed gates).
        private static readonly Vector3 HubReturnPoint = new Vector3(-11.5f, 0.15f, 0f);
        private static readonly float[] CorridorX = { -9f, -3f, 3f, 9f };

        [MenuItem("Dark Fantasy/Castle/Add Tutorial To Hub")]
        public static void Add()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != HubSceneName)
            {
                Debug.LogError($"[Castle] Open the {HubSceneName} scene first (active scene is '{scene.name}').");
                return;
            }
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name != RootName) continue;
                Debug.LogWarning($"[Castle] '{RootName}' already exists in {HubSceneName}; nothing added. Delete it first to rebuild.");
                return;
            }

            var tuning = LoadOrCreateTuning();
            var stone = AssetDatabase.LoadAssetAtPath<GameObject>(StonePrefabPath);
            var stoneMat = HubSceneBuilder.LoadOrCreateMaterial("M_HubStone", new Color(0.27f, 0.25f, 0.23f));
            var floorMat = HubSceneBuilder.LoadOrCreateMaterial("M_HubFloor", new Color(0.20f, 0.185f, 0.17f));
            var woodMat = HubSceneBuilder.LoadOrCreateMaterial("M_HubWood", new Color(0.29f, 0.23f, 0.16f));
            var orbMat = HubSceneBuilder.LoadOrCreatePortalMaterial();

            Undo.SetCurrentGroupName("Add castle tutorial");
            int group = Undo.GetCurrentGroup();
            var root = new GameObject(RootName);
            root.transform.position = Origin;
            var t = root.transform;
            int pieces = 0;

            // Floor under corridors, hall and exit lane.
            Cube(t, "Floor", new Vector3(0f, -.25f, 42f), new Vector3(34f, .5f, 96f), floorMat, ref pieces);

            // Corridor walls (shared between neighbours) and the hall shell.
            for (int i = 0; i < 5; i++)
                Cube(t, "Corridor Wall " + i, new Vector3(-12f + i * 6f, 2f, 18f), new Vector3(.4f, 4f, 36f), stoneMat, ref pieces);
            Cube(t, "Hall Wall West", new Vector3(-16f, 2.5f, 53f), new Vector3(.4f, 5f, 34f), stoneMat, ref pieces);
            Cube(t, "Hall Wall East", new Vector3(16f, 2.5f, 53f), new Vector3(.4f, 5f, 34f), stoneMat, ref pieces);
            Cube(t, "Hall Front West", new Vector3(-14f, 2.5f, 36f), new Vector3(4f, 5f, .4f), stoneMat, ref pieces);
            Cube(t, "Hall Front East", new Vector3(14f, 2.5f, 36f), new Vector3(4f, 5f, .4f), stoneMat, ref pieces);
            Cube(t, "Hall Back West", new Vector3(-9f, 2.5f, 70f), new Vector3(14f, 5f, .4f), stoneMat, ref pieces);
            Cube(t, "Hall Back East", new Vector3(9f, 2.5f, 70f), new Vector3(14f, 5f, .4f), stoneMat, ref pieces);
            Cube(t, "Exit Lane Wall West", new Vector3(-2f, 2.5f, 77f), new Vector3(.4f, 5f, 14f), stoneMat, ref pieces);
            Cube(t, "Exit Lane Wall East", new Vector3(2f, 2.5f, 77f), new Vector3(.4f, 5f, 14f), stoneMat, ref pieces);
            Cube(t, "Exit Lane End", new Vector3(0f, 2.5f, 84f), new Vector3(4.4f, 5f, .4f), stoneMat, ref pieces);

            // Corridors: spawn, jump hurdle, crouch beam, reach zone, stone, throw target, stealth lane, secret ledge.
            var spawns = new Transform[CorridorX.Length];
            int stones = 0;
            for (int i = 0; i < CorridorX.Length; i++)
            {
                float x = CorridorX[i];
                string n = "Corridor " + (i + 1) + " ";
                var spawn = new GameObject(n + "Spawn").transform;
                spawn.SetParent(t, false); spawn.localPosition = new Vector3(x, .15f, 2f);
                spawns[i] = spawn;

                Cube(t, n + "Jump Hurdle", new Vector3(x, .35f, 8f), new Vector3(3.6f, .7f, .4f), woodMat, ref pieces);
                Cube(t, n + "Crouch Beam", new Vector3(x, 2.4f, 13f), new Vector3(3.6f, 2.6f, .4f), woodMat, ref pieces);
                Zone<TutorialReachZone>(t, n + "Move Jump Crouch Zone", new Vector3(x, 1.5f, 17f), new Vector3(3.6f, 3f, 1.5f), TutorialStep.MoveJumpCrouch);

                if (stone != null)
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(stone, t);
                    instance.name = n + "Stone";
                    instance.transform.localPosition = new Vector3(x, .5f, 20f);
                    stones++;
                }
                else
                {
                    var marker = new GameObject(n + "Stone Spawn (prefab missing)").transform;
                    marker.SetParent(t, false); marker.localPosition = new Vector3(x, .5f, 20f);
                }
                BuildThrowTarget(t, n + "Throw Target", new Vector3(x, 1.4f, 24f), i + 1, woodMat);

                Cube(t, n + "Stealth Lintel", new Vector3(x, 2.4f, 30f), new Vector3(3.6f, 2.6f, 6f), stoneMat, ref pieces);
                Zone<TutorialReachZone>(t, n + "Stealth Zone", new Vector3(x, 1.5f, 34.5f), new Vector3(3.6f, 3f, 1.4f), TutorialStep.StealthPass);

                Cube(t, n + "Secret Ledge Low", new Vector3(x + 1.3f, .3f, 10f), new Vector3(1.2f, .6f, 1.2f), woodMat, ref pieces);
                Cube(t, n + "Secret Ledge High", new Vector3(x + 1.3f, .6f, 11.6f), new Vector3(1.2f, 1.2f, 1.2f), woodMat, ref pieces);
                BuildSecret(t, n + "Secret", new Vector3(x + 1.3f, 1.9f, 11.6f), orbMat);

                AddLight(t, n + "Light A", new Vector3(x, 3.4f, 10f), new Color(1f, .62f, .3f), 9f);
                AddLight(t, n + "Light B", new Vector3(x, 3.4f, 26f), new Color(1f, .62f, .3f), 9f);
            }

            // Meeting hall: dialogue marker, hall volume, lights.
            var anchor = new GameObject("GroupDialogueAnchor").transform;
            anchor.SetParent(t, false); anchor.localPosition = new Vector3(0f, 0f, 50f);
            var hallObj = new GameObject("Meeting Hall Volume");
            hallObj.transform.SetParent(t, false); hallObj.transform.localPosition = new Vector3(0f, 1.5f, 53f);
            var hall = hallObj.AddComponent<TutorialVolume>();
            SetVolume(hall, Vector3.zero, new Vector3(30f, 3f, 28f));
            AddLight(t, "Hall Light West", new Vector3(-8f, 4.5f, 50f), new Color(1f, .62f, .3f), 14f);
            AddLight(t, "Hall Light East", new Vector3(8f, 4.5f, 50f), new Color(1f, .62f, .3f), 14f);

            // Orb with pedestal, and the equip check beside it.
            Cube(t, "Orb Pedestal", new Vector3(0f, .5f, 60f), new Vector3(1.4f, 1f, 1.4f), stoneMat, ref pieces);
            var orbObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orbObj.name = "Necromancer Orb";
            orbObj.transform.SetParent(t, false);
            orbObj.transform.localPosition = new Vector3(0f, 1.9f, 60f);
            orbObj.transform.localScale = Vector3.one * 1.6f;
            orbObj.GetComponent<Renderer>().sharedMaterial = orbMat;
            var orb = orbObj.AddComponent<NecromancerOrb>();
            AddLight(orbObj.transform, "Orb Light", Vector3.zero, new Color(.52f, .24f, .85f), 10f, 3f);
            Zone<TutorialEquipCheck>(t, "Equip Check Zone", new Vector3(7f, 1.5f, 62f), new Vector3(5f, 3f, 5f), TutorialStep.InspectEquip);

            // Gated exit and the lane back to the hub's portal area.
            var gateObj = new GameObject("Tutorial Gate");
            gateObj.transform.SetParent(t, false); gateObj.transform.localPosition = new Vector3(0f, 0f, 70f);
            var blocker = Cube(gateObj.transform, "Gate Blocker", new Vector3(0f, 1.75f, 0f), new Vector3(4f, 3.5f, .5f), orbMat, ref pieces);
            var gate = gateObj.AddComponent<TutorialGate>();
            var gateSo = new SerializedObject(gate);
            gateSo.FindProperty("blocker").objectReferenceValue = blocker;
            gateSo.ApplyModifiedPropertiesWithoutUndo();

            var returnPoint = new GameObject("Hub Return Point").transform;
            returnPoint.SetParent(t, false);
            returnPoint.position = HubReturnPoint;
            returnPoint.rotation = Quaternion.Euler(0f, -90f, 0f);
            var exitObj = new GameObject("Exit Portal Zone");
            exitObj.transform.SetParent(t, false); exitObj.transform.localPosition = new Vector3(0f, 1.5f, 82f);
            var exitVolume = exitObj.AddComponent<TutorialVolume>();
            SetVolume(exitVolume, Vector3.zero, new Vector3(3.6f, 3f, 2f));
            var exit = exitObj.AddComponent<TutorialExitPortal>();
            var exitSo = new SerializedObject(exit);
            exitSo.FindProperty("returnPoint").objectReferenceValue = returnPoint;
            exitSo.ApplyModifiedPropertiesWithoutUndo();

            // The session-level controller.
            root.AddComponent<NetworkObject>();
            var controller = root.AddComponent<CastleTutorialController>();
            var so = new SerializedObject(controller);
            so.FindProperty("tuning").objectReferenceValue = tuning;
            var spawnArray = so.FindProperty("corridorSpawns");
            spawnArray.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++) spawnArray.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            so.FindProperty("orbPoint").objectReferenceValue = orbObj.transform;
            so.FindProperty("meetingHall").objectReferenceValue = hall;
            so.ApplyModifiedPropertiesWithoutUndo();
            var orbSo = new SerializedObject(orb);
            orbSo.FindProperty("pullPoint").objectReferenceValue = orbObj.transform;
            orbSo.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(root, "Add castle tutorial");
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log($"[DarkFantasy] Castle tutorial added to {HubSceneName} at {Origin}: 4 corridors, {pieces} greybox pieces, " +
                      $"{stones} stones, orb, gate, GroupDialogueAnchor. Scene NOT saved. Tuning: {TuningPath}");
        }

        [MenuItem("Dark Fantasy/Castle/Add Tutorial To Hub", true)]
        private static bool Validate() => SceneManager.GetActiveScene().name == HubSceneName;

        // ------------------------------------------------------------------ helpers

        private static CastleTuning LoadOrCreateTuning()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<CastleTuning>(TuningPath);
            if (tuning != null) return tuning;
            if (!AssetDatabase.IsValidFolder(TuningFolder)) AssetDatabase.Refresh();
            if (!AssetDatabase.IsValidFolder(TuningFolder)) AssetDatabase.CreateFolder("Assets/Game/Data", "Castle");
            tuning = ScriptableObject.CreateInstance<CastleTuning>();
            AssetDatabase.CreateAsset(tuning, TuningPath);
            AssetDatabase.SaveAssets();
            return tuning;
        }

        private static GameObject Cube(Transform parent, string name, Vector3 center, Vector3 size, Material material, ref int counter)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            counter++;
            return go;
        }

        private static void SetVolume(TutorialVolume volume, Vector3 center, Vector3 size)
        {
            var so = new SerializedObject(volume);
            so.FindProperty("center").vector3Value = center;
            so.FindProperty("size").vector3Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Zone<T>(Transform parent, string name, Vector3 center, Vector3 size, TutorialStep step) where T : TutorialStepTrigger
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var volume = go.AddComponent<TutorialVolume>();
            SetVolume(volume, Vector3.zero, size);
            var trigger = go.AddComponent<T>();
            var so = new SerializedObject(trigger);
            so.FindProperty("step").enumValueIndex = (int)step;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildThrowTarget(Transform parent, string name, Vector3 center, int id, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true; box.size = new Vector3(1.8f, 1.8f, 1.2f);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Target Disc";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(go.transform, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = new Vector3(1.4f, .06f, 1.4f);
            disc.GetComponent<Renderer>().sharedMaterial = material;
            var target = go.AddComponent<TutorialThrowTarget>();
            var so = new SerializedObject(target);
            so.FindProperty("targetId").intValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildSecret(Transform parent, string name, Vector3 center, Material glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var volume = go.AddComponent<TutorialVolume>();
            SetVolume(volume, Vector3.zero, new Vector3(1f, 1.2f, 1f));
            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Secret Visual";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * .3f;
            visual.GetComponent<Renderer>().sharedMaterial = glow;
            var pickup = go.AddComponent<TutorialSecretPickup>();
            var so = new SerializedObject(pickup);
            so.FindProperty("step").enumValueIndex = (int)TutorialStep.Secret;
            so.FindProperty("visual").objectReferenceValue = visual;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddLight(Transform parent, string name, Vector3 localPosition, Color color, float range, float intensity = 2.5f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity;
            light.shadows = LightShadows.None;
        }
    }
}
