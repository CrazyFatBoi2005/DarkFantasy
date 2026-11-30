using System;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Net;
using DarkFantasy.Tests;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmSheepSetup
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string Generated = "Assets/Game/Art/FarmSheepIntake";
        private const string ReviewPath = "output/sheep-inspection";

        public static void Survey()
        {
            var s = EditorSceneManager.OpenScene(ScenePath);
            var all = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            var report = all.Where(t => t.name.StartsWith("Ordinary sheep") || t.name.Contains("Front door") ||
                t.name.Contains("Frank greeting") || t.name.Contains("silhouette proxy") || t.name.Contains("Pen side") ||
                t.name.Contains("pen fence") || t.name.Contains("Backyard") || t.name.Contains("Front entry") ||
                t.name.Contains("hall") && t.position.y > -5 ||
                t.TryGetComponent<NetworkManager>(out _) || t.name == "Player" || t.name.Contains("yard fence"))
                .Select(t => $"{t.name} {t.position:F2} rot={t.eulerAngles:F0} active={t.gameObject.activeInHierarchy} parent={t.parent?.name}");
            Directory.CreateDirectory(ReviewPath);
            File.WriteAllLines(ReviewPath + "/scene.txt", report);
        }

        private static void Set(Object target, string key, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(key).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Node(string name, Transform parent, Vector3 world)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.position = world; return t;
        }

        private static Vector3 OnGround(Collider ground, float x, float z)
        {
            if (!ground.Raycast(new Ray(new Vector3(x, 30f, z), Vector3.down), out var hit, 60f))
                throw new InvalidOperationException($"Missing yard ground at {x},{z}.");
            return hit.point + Vector3.up * .025f;
        }

        private static GameObject Block(string name, Transform root, Vector3 at, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(root, false); go.transform.position = at; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void Fence(Transform root, Collider ground, Vector2 a, Vector2 b, int seed)
        {
            var route = Node("Grounded livestock fence", root, Vector3.zero).gameObject.AddComponent<FenceRoute>();
            var data = new SerializedObject(route);
            data.FindProperty("bank").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FenceBank>("Assets/Game/Art/FarmFences/FarmFenceBank.asset");
            data.FindProperty("seed").intValue = seed;
            data.FindProperty("snapToGround").boolValue = true;
            data.FindProperty("endPost").boolValue = true;
            var colliders = data.FindProperty("ground"); colliders.arraySize = 1;
            colliders.GetArrayElementAtIndex(0).objectReferenceValue = ground;
            var points = data.FindProperty("points");
            points.arraySize = Mathf.CeilToInt(Vector2.Distance(a,b) / 5f) + 1;
            for (int i = 0; i < points.arraySize; i++)
            {
                var xz = Vector2.Lerp(a,b,i/(float)(points.arraySize-1));
                var point = Node("Fence point " + i, route.transform, OnGround(ground,xz.x,xz.y));
                point.gameObject.AddComponent<FencePoint>();
                points.GetArrayElementAtIndex(i).objectReferenceValue = point;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            FenceRouteEditor.Build(route);
        }

        private static void Label(Transform root, Vector3 point, string caption)
        {
            var t = Node(caption, root, point);
            var text = t.gameObject.AddComponent<TextMesh>();
            text.text = caption; text.fontSize = 50; text.characterSize = .06f; text.anchor = TextAnchor.LowerCenter;
            text.color = new Color(.73f,.69f,.59f);
            text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Art/Fonts/Resources/Fonts/DialogueInter.ttf");
            if (text.font) t.GetComponent<Renderer>().sharedMaterial = text.font.material;
        }
        [MenuItem("Dark Fantasy/Franks Conveyor/Install two-sheep intake")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var roots = scene.GetRootGameObjects();
            if (roots.Any(r => r.GetComponent<FarmSheepRound>())) return;
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Named(string n) => all.Single(t => t && t.name == n);
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var terrain = Named("Relief | Continuous authoritative terrain").GetComponent<Collider>();
            var frank = Named("Frank | silhouette proxy");
            var greeting = Named("Frank greeting | daytime interaction");
            var entrance = Named("Front door | locked at night");
            var preview = roots.Single(g => g.name == "Player");
            if (!level || !terrain || !entrance || !preview) throw new InvalidOperationException("Expected farm references are missing.");
            Directory.CreateDirectory(ReviewPath);
            if (!File.Exists(ReviewPath + "/FranksConveyor.before.unity"))
                File.Copy(ScenePath, ReviewPath + "/FranksConveyor.before.unity");
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/Game/Art", "FarmSheepIntake");
            var art = "Assets/Game/Art/FranksFarmArchitecture/";
            var wood = AssetDatabase.LoadAssetAtPath<Material>(art + "Old_oak.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>(art + "Black_iron.mat");
            var eyes = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Sheep/GaitV4/SheepV4HumanEyes.mat");
            if (!wood || !iron || !eyes) throw new InvalidOperationException("Missing sheep or fence materials.");

            // Rebuild only the upper livestock fences and replace the twelve old daytime sheep.
            foreach (var t in all.Where(t => t && (t.name == "Ordinary sheep" && t.position.z > 57 && t.position.z < 90 ||
                t.name is "Livestock pen 0" or "Livestock pen 1" or "Livestock pen 2" ||
                t.name.StartsWith("Livestock habitat "))).ToArray()) Object.DestroyImmediate(t.gameObject);
            foreach (var action in level.gameObject.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ConveyorInteraction>(true)))
                if (action.Action is FarmAction.Feed or FarmAction.Pump or FarmAction.Brush) Object.DestroyImmediate(action);
            foreach (var t in all.Where(t => t && t.name == "Brush bench"))
                t.gameObject.SetActive(false);
            var farm = Named("04 | Spacious surface farm");
            // Move the old troughs out of the new through lane. One remains as a recognizable prop.
            var troughs = farm.Cast<Transform>().Where(t => t.name is "Trough" or "Trough water").ToArray();
            foreach (var t in troughs)
                if (t && t.position.z > 58f && t.position.z < 90f)
                {
                    if (t.position.z > 70f) Object.DestroyImmediate(t.gameObject);
                    else t.position += new Vector3(-4.0f,0,1f);
                }
            foreach (var t in all.Where(t => t && (t.name == "Water pump" || t.name == "Pump handle")))
            {
                var shifted = OnGround(terrain,-15.7f,71.2f);
                t.position = new Vector3(shifted.x + (t.name == "Pump handle" ? .35f : 0), t.position.y, shifted.z);
            }

            var root = Node("Surface | sheep inspection and quarantine", null, Vector3.zero);
            var yard = Node("Livestock yard", root, Vector3.zero);
            Fence(yard, terrain, new Vector2(-29,59), new Vector2(-29,89), 180);
            Fence(yard, terrain, new Vector2(-29,59), new Vector2(-17.3f,59), 181);
            Fence(yard, terrain, new Vector2(-29,89), new Vector2(-17.3f,89), 182);
            Fence(yard, terrain, new Vector2(-17.3f,59), new Vector2(-17.3f,72.4f), 183);
            Fence(yard, terrain, new Vector2(-17.3f,75.7f), new Vector2(-17.3f,89), 184);
            Fence(yard, terrain, new Vector2(-29,79), new Vector2(-24.6f,79), 185);
            Fence(yard, terrain, new Vector2(-21.3f,79), new Vector2(-17.3f,79), 186);
            var pen = Node("Healthy sheep | delivery volume", yard, OnGround(terrain,-23.2f,83.7f) + Vector3.up * .65f)
                .gameObject.AddComponent<BoxCollider>();
            pen.isTrigger = true; pen.size = new Vector3(11f,2.4f,8.4f);
            Label(yard, OnGround(terrain,-23.9f,79.15f) + Vector3.up * 1.22f, "ЗДОРОВЫЕ");
            Label(yard, OnGround(terrain,-17.6f,75.8f) + Vector3.up * 1.25f, "ОСМОТР");

            var cage = Node("Quarantine | open iron cage", yard, OnGround(terrain,-22.7f,64.7f));
            var seat = Node("Sheep seat", cage, cage.position + new Vector3(0,.14f,-1.02f));
            seat.rotation = Quaternion.Euler(0,0,0);
            Block("Iron floor", cage, cage.position + new Vector3(0,.06f,-.98f), new Vector3(2.1f,.12f,2.15f), iron);
            Block("Iron roof", cage, cage.position + new Vector3(0,1.7f,-.98f), new Vector3(2.1f,.12f,2.15f), iron);
            for (int i = 0; i <= 6; i++)
            {
                var offset = -1f + i / 3f;
                Block("Back bar", cage, cage.position + new Vector3(offset,.9f,-2f), new Vector3(.09f,1.72f,.09f), iron);
                foreach (float side in new[]{-1f,1f})
                    Block("Side bar", cage, cage.position + new Vector3(side,.9f,offset-1f), new Vector3(.09f,1.72f,.09f), iron);
            }
            var cageGate = Node("Quarantine door hinge", cage, cage.position + Vector3.left);
            for (int i = 0; i <= 6; i++)
                Block("Door bar", cageGate, cageGate.position + new Vector3(i / 3f,.88f,0), new Vector3(.075f,1.72f,.075f), iron);
            foreach (float y in new[]{.2f,1.5f})
                Block("Door brace", cageGate, cageGate.position + new Vector3(1f,y,0), new Vector3(2f,.1f,.10f), iron);
            cageGate.localRotation = Quaternion.Euler(0,105f,0);
            Label(cage, cage.position + Vector3.up * 1.79f, "КАРАНТИН");

            var sheepPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab");
            var animals = new FarmSheepActor[2];
            for (int i = 0; i < animals.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(sheepPrefab, scene);
                instance.name = i == 0 ? "Intake sheep 01" : "Intake sheep 02";
                instance.transform.SetParent(yard, false);
                instance.transform.SetPositionAndRotation(OnGround(terrain, i == 0 ? -21.8f : -24.8f, i == 0 ? 74.0f : 69.25f), Quaternion.Euler(0,90,0));
                var agent = instance.GetComponent<SheepWanderAgent>();
                var skin = new SerializedObject(agent).FindProperty("wool").objectReferenceValue as Renderer;
                if (!skin) throw new InvalidOperationException("Sheep wool renderer is missing.");
                // The server controls placement. A kinematic Rigidbody would also own the same transform.
                PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.OutermostRoot,InteractionMode.AutomatedAction);
                Object.DestroyImmediate(agent);
                var rb = instance.GetComponent<Rigidbody>(); if (rb) Object.DestroyImmediate(rb);
                var head = instance.GetComponentsInChildren<Transform>(true).Single(t => string.Equals(t.name,"head",StringComparison.OrdinalIgnoreCase));
                instance.AddComponent<NetworkObject>();
                instance.AddComponent<NetworkTransform>();
                var actor = instance.AddComponent<FarmSheepActor>();
                actor.Configure(head, instance.GetComponentInChildren<Animator>(), skin, i == 1 ? eyes : null, wood);
                animals[i] = actor;
            }

            var oldSource = greeting.GetComponent<WorkerDialogueNpc>();
            if (oldSource) Object.DestroyImmediate(oldSource);
            var oldStaging = greeting.GetComponent<WorkerDialogueStaging>();
            if (oldStaging) Object.DestroyImmediate(oldStaging);
            foreach (var t in greeting.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Frank dialogue world panel"))
                t.gameObject.SetActive(false);
            var graph = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Data/FarmFrankIntake.json");
            if (!graph || DialogueGraph.Parse(graph.text).Mode != DialogueMode.Group)
                throw new InvalidOperationException("The Frank group graph is missing.");
            var source = greeting.gameObject.AddComponent<DialogueSource>();
            var so = new SerializedObject(source);
            var npc = frank.GetComponentInChildren<DialogueNpc>(true);
            if (npc && npc.Dialogue("intake"))
            {
                so.FindProperty("npc").objectReferenceValue = npc;
                so.FindProperty("npcDialogue").stringValue = "intake";
            }
            else so.FindProperty("graphData").objectReferenceValue = graph;
            so.FindProperty("sourceId").stringValue = FarmSheepRound.FrankId;
            so.FindProperty("speakerName").stringValue = "Фрэнк";
            so.FindProperty("prompt").stringValue = "E — поговорить с Фрэнком";
            so.ApplyModifiedPropertiesWithoutUndo();

            var doorway = Node("House threshold | Frank enters last", root, new Vector3(0,6.4f,0));
            var corridor = Node("Corridor | closed side doors", root, Vector3.zero);
            foreach (float x in new[]{-2f,2f})
            foreach (float z in new[]{4.4f,13.4f})
            {
                Block("Closed oak side door", corridor, new Vector3(x,7.71f,z), new Vector3(.16f,2.64f,2.77f), wood);
                var pull = new Vector3(x - Mathf.Sign(x) * .10f,7.62f,z + .93f);
                Block("Iron door pull", corridor, pull, new Vector3(.08f,.22f,.11f), iron);
            }
            var round = root.gameObject.AddComponent<FarmSheepRound>();
            round.Configure(source, frank, doorway, entrance.gameObject, animals, terrain, pen, cage, cageGate, seat);
            Set(level,"sheepRound",round);
            var director = new GameObject("Farm dialogue director").AddComponent<DialogueDirector>();
            // The director adds the input component in Awake; author one here to configure E for the farm.
            var talk = director.gameObject.AddComponent<DialogueInteractor>();
            var talkData = new SerializedObject(talk);
            talkData.FindProperty("interactKey").intValue = (int)Key.E; talkData.ApplyModifiedPropertiesWithoutUndo();

            var networkPlayer = CreateNetworkPlayer(preview);
            var net = new GameObject("Farm | local cooperative playtest");
            var manager = net.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            var transport = net.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 17843, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = networkPlayer;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            var offlineCamera = preview.GetComponentInChildren<Camera>(true);
            var lobby = net.AddComponent<FarmSheepPlaytest>();
            lobby.Configure(level, preview, offlineCamera);
            // Main Lobby/PortalFlow is outside this slice. Start a local pair directly in this scene.
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the farm scene.");
            Debug.Log("[DarkFantasy] Installed two surface sheep, shared briefing, yard destinations and local co-op entry.");
        }

        public static void ApplyCoopFixes()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var lobby = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            var manager = lobby.GetComponent<NetworkManager>();
            var playerPath = AssetDatabase.GetAssetPath(manager.NetworkConfig.PlayerPrefab);
            var lanternPath = Generated + "/FarmNetworkLantern.prefab";
            var player = PrefabUtility.LoadPrefabContents(playerPath);
            GameObject lantern;
            try
            {
                var hands = player.GetComponent<DarkFantasy.Items.ItemHands>();
                var input = new SerializedObject(hands);
                var starting = input.FindProperty("startingItem");
                var source = starting.objectReferenceValue as DarkFantasy.Items.HeldItem;
                lantern = AssetDatabase.LoadAssetAtPath<GameObject>(lanternPath);
                if (!lantern)
                {
                    if (!source) throw new InvalidOperationException("The authored farm lantern is missing.");
                    var clone = Object.Instantiate(source.gameObject);
                    clone.name = "Farm network lantern";
                    clone.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                    foreach (var c in clone.GetComponentsInChildren<Collider>(true)) c.enabled = true;
                    clone.AddComponent<NetworkObject>();
                    clone.AddComponent<DarkFantasy.Items.NetworkArtifactCarry>();
                    lantern = PrefabUtility.SaveAsPrefabAsset(clone,lanternPath);
                    Object.DestroyImmediate(clone);
                }
                starting.objectReferenceValue = null;
                input.FindProperty("takeKey").intValue = (int)Key.E;
                input.FindProperty("throwKey").intValue = (int)Key.Q;
                input.ApplyModifiedPropertiesWithoutUndo();
                foreach (var former in player.GetComponentsInChildren<DarkFantasy.Items.HeldItem>(true))
                    Object.DestroyImmediate(former.gameObject);
                PrefabUtility.SaveAsPrefabAsset(player,playerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            Set(lobby,"networkLantern",lantern);
            int items = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<DarkFantasy.Items.HeldItem>(false))
            {
                if (item.GetComponentInParent<DarkFantasy.Items.ItemHands>()) continue;
                if (!item.GetComponent<NetworkObject>()) item.gameObject.AddComponent<NetworkObject>();
                if (!item.GetComponent<DarkFantasy.Items.NetworkArtifactCarry>()) item.gameObject.AddComponent<DarkFantasy.Items.NetworkArtifactCarry>();
                items++;
            }

            var lift = Object.FindAnyObjectByType<RuneFreightLift>();
            var liftNet = Object.FindAnyObjectByType<FarmLiftNetwork>() ?? new GameObject("Farm | shared freight lift").AddComponent<FarmLiftNetwork>();
            var controls = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorInteraction>(true))
                .Where(o => o.Lift == lift && o.gameObject.activeInHierarchy).ToArray();
            if (controls.Length == 0) throw new InvalidOperationException("No installed lift controls.");
            liftNet.Configure(lift,controls);
            Set(liftNet,"round",Object.FindAnyObjectByType<FarmSheepRound>());
            foreach (var sheep in Object.FindObjectsByType<FarmSheepActor>())
            {
                var tuning = new SerializedObject(sheep);
                tuning.FindProperty("slack").floatValue = 1.55f;
                tuning.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var text in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<TMPro.TMP_Text>(true)))
                if (text.text.StartsWith("F · ") && text.text.Contains("РУНА"))
                    text.text = "E" + text.text.Substring(1);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the farm co-op fixes.");
            Debug.Log($"[DarkFantasy] Farm co-op: lantern, {items} shared props, {controls.Length} shared lift controls, E/Q/Ctrl.");
        }

        private static GameObject CreateNetworkPlayer(GameObject preview)
        {
            const string path = SharedPlayer.Path;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) is { } existing && existing) return existing;
            var clone = Object.Instantiate(preview);
            clone.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            if (PrefabUtility.IsPartOfPrefabInstance(clone))
                PrefabUtility.UnpackPrefabInstance(clone,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            if (!clone.GetComponent<NetworkObject>()) clone.AddComponent<NetworkObject>();
            var sync = clone.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            clone.AddComponent<NetPlayer>();
            clone.AddComponent<FarmSheepInspectionPose>();
            foreach (var old in clone.GetComponents<WorkerDialogueInteractor>()) Object.DestroyImmediate(old);
            var prefab = PrefabUtility.SaveAsPrefabAsset(clone,path);
            Object.DestroyImmediate(clone);
            return prefab;
        }
    }
}
