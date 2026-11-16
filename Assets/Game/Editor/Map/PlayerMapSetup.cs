using System.IO;
using System.Linq;
using DarkFantasy.Map;
using DarkFantasy.Net;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class PlayerMapSetup
    {
        public const string Root = "Assets/Game/MapLab";
        public const string ScenePath = Root + "/PlayerMapLab.unity";
        [MenuItem("Dark Fantasy/Map/Open Lab and Play")]
        public static void OpenAndPlay()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.playModeStateChanged -= ReportLabReady;
            EditorApplication.playModeStateChanged += ReportLabReady;
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.isPlaying = true;
        }

        private static void ReportLabReady(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= ReportLabReady;
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            Debug.Log("[MapLabReady] Play=" + EditorApplication.isPlaying + " Scene=" + SceneManager.GetActiveScene().path);
        }

        [MenuItem("Dark Fantasy/Map/Create Standalone Lab")]
        public static void Build()
        {
            Directory.CreateDirectory(Root); AssetDatabase.Refresh();
            var definition = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/LabMap.asset");
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<MapDefinition>();
                AssetDatabase.CreateAsset(definition, Root + "/LabMap.asset");
            }
            if (!definition.IsValid)
            {
                var so = new SerializedObject(definition);
                so.FindProperty("locationId").stringValue = "player-map-lab";
                so.FindProperty("worldBounds").rectValue = new Rect(-16, -16, 32, 32);
                var floors = so.FindProperty("floors"); floors.arraySize = 2;
                for (int f = 0; f < 2; f++)
                {
                    var floor = floors.GetArrayElementAtIndex(f);
                    floor.FindPropertyRelative("id").stringValue = "floor-" + f;
                    floor.FindPropertyRelative("label").stringValue = f == 0 ? "Ground" : "Upper";
                    floor.FindPropertyRelative("minHeight").floatValue = f == 0 ? -4 : 4;
                    floor.FindPropertyRelative("maxHeight").floatValue = f == 0 ? 4 : 12;
                    floor.FindPropertyRelative("markerHeight").floatValue = f * 5 + 1;
                    var texture = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                    texture.name = "Temporary floor " + f;
                    var pixels = new Color32[256 * 256];
                    for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                    {
                        bool wall = x < 9 || y < 9 || x > 246 || y > 246 || (Mathf.Abs(x - 128) < 3 && Mathf.Abs(y - 128) > 12);
                        pixels[y * 256 + x] = wall ? new Color32(180,180,180,255) : new Color32(65,65,65,255);
                    }
                    texture.SetPixels32(pixels); texture.Apply();
                    AssetDatabase.AddObjectToAsset(texture, definition);
                    floor.FindPropertyRelative("plan").objectReferenceValue = texture;
                    var landmarks = floor.FindPropertyRelative("landmarks"); landmarks.arraySize = 1;
                    landmarks.GetArrayElementAtIndex(0).FindPropertyRelative("label").stringValue = "Passage";
                    landmarks.GetArrayElementAtIndex(0).FindPropertyRelative("position").vector2Value = Vector2.zero;
                }
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(definition);
            }
            AssetDatabase.SaveAssets();
            if (!definition.IsValid) throw new System.InvalidOperationException($"Invalid generated definition: bounds={definition.WorldBounds} cell={definition.CellSize} floors={definition.Floors.Length} id={definition.LocationId}");
            var previous = SceneManager.GetActiveScene();
            bool replaceEmpty = string.IsNullOrEmpty(previous.path) && previous.rootCount == 0;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, replaceEmpty ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var player = MakePlayer("Map Player");
                player.AddComponent<NetworkObject>();
                player.AddComponent<NetPlayer>();
                player.AddComponent<NetworkTransform>().AuthorityMode = NetworkTransform.AuthorityModes.Owner;
                var prefab = PrefabUtility.SaveAsPrefabAsset(player, Root + "/MapPlayer.prefab");
                Object.DestroyImmediate(player);
                var offline = MakePlayer("Offline Player");
                var network = new GameObject("Map Network").AddComponent<NetworkManager>();
                network.NetworkConfig ??= new NetworkConfig();
                network.NetworkConfig.NetworkTransport = network.gameObject.AddComponent<UnityTransport>();
                network.NetworkConfig.PlayerPrefab = prefab;
                network.NetworkConfig.EnableSceneManagement = true;
                network.AddNetworkPrefab(prefab);
                var map = new GameObject("Shared Map").AddComponent<MapSession>();
                var mapSo = new SerializedObject(map);
                mapSo.FindProperty("definition").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/LabMap.asset");
                mapSo.FindProperty("offlinePlayer").objectReferenceValue = offline.transform;
                mapSo.FindProperty("revealRadius").floatValue = 10f;
                mapSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(map);
                if (map.Definition == null) throw new System.InvalidOperationException("Map reference was not applied");
                var controls = new GameObject("Map Lab Controls").AddComponent<MapLabControls>();
                var controlsSo = new SerializedObject(controls);
                controlsSo.FindProperty("offlinePlayer").objectReferenceValue = offline;
                controlsSo.FindProperty("session").objectReferenceValue = map;
                controlsSo.ApplyModifiedPropertiesWithoutUndo();
                for (int f = 0; f < 2; f++)
                {
                    float h = f * 5;
                    Cube("Floor " + f, new Vector3(0,h-.25f,0), new Vector3(32,.5f,32));
                    Cube("North wall",new Vector3(0,h+1.5f,15),new Vector3(30,3,.3f));
                    Cube("South wall",new Vector3(0,h+1.5f,-15),new Vector3(30,3,.3f));
                    Cube("East wall",new Vector3(15,h+1.5f,0),new Vector3(.3f,3,30));
                    Cube("West wall",new Vector3(-15,h+1.5f,0),new Vector3(.3f,3,30));
                    Cube("Divider north",new Vector3(0,h+1.5f,8),new Vector3(.4f,3,14));
                    Cube("Divider south",new Vector3(0,h+1.5f,-8),new Vector3(.4f,3,14));
                }
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "Ping test crate";
                crate.transform.position = new Vector3(-6,.65f,-2);
                crate.transform.localScale = new Vector3(1.15f,1.3f,1.15f);
                crate.AddComponent<MapPingTarget>();
                crate.AddComponent<NetworkObject>();
                var light = new GameObject("Lab light").AddComponent<Light>(); light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(45,-30,0);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                var scenes = EditorBuildSettings.scenes.ToList();
                if (!scenes.Any(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath,true)); EditorBuildSettings.scenes = scenes.ToArray(); }
                AssetDatabase.SaveAssets();
                Debug.Log("[DarkFantasy] Map Lab: 2 floors, 1 map definition, offline player and network player prefab.");
            }
            finally
            {
                if (!replaceEmpty) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }
        private static GameObject MakePlayer(string name)
        {
            var player = new GameObject(name); player.transform.position = new Vector3(-6,1,-6);
            var controller = player.AddComponent<CharacterController>(); controller.height = 1.8f; controller.center = Vector3.up * .9f;
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0,1.62f,.32f);
            var camera = cameraObject.AddComponent<Camera>(); camera.tag = "MainCamera"; camera.nearClipPlane = .05f;
            cameraObject.AddComponent<AudioListener>();
            var movement = player.AddComponent<FirstPersonController>();
            var so = new SerializedObject(movement); so.FindProperty("cameraPivot").objectReferenceValue = camera.transform;
            so.FindProperty("showDebugOverlay").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx");
            if (!source) throw new System.InvalidOperationException("Watcher player model is missing.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source,player.transform);
            model.name = "Watcher skeleton";
            var animator = model.GetComponent<Animator>();
            if (!animator || !animator.isHuman || !animator.avatar || !animator.avatar.isValid)
                throw new System.InvalidOperationException("The Watcher needs a valid humanoid avatar for the ping gesture.");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Watcher/Watcher_Matte.mat");
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (!material) break;
                var slots = renderer.sharedMaterials;
                for (int i=0;i<slots.Length;i++) slots[i] = material;
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            RestArm(animator,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,-1);
            RestArm(animator,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,1);
            var grip = AssetDatabase.LoadAssetAtPath<WatcherMapGrip>("Assets/Game/Art/Watcher/Map/FieldMapGrip.asset");
            var paper = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/Watcher/Map/FieldMapPaper.png");
            if (!grip || !paper) throw new System.InvalidOperationException("The map lab needs the shared Watcher field-map assets.");
            player.AddComponent<WatcherMapPose>().Configure(grip, paper);
            return player;
        }
        private static void RestArm(Animator animator,HumanBodyBones shoulder,HumanBodyBones elbow,HumanBodyBones wrist,float side)
        {
            var upper = animator.GetBoneTransform(shoulder);
            var lower = animator.GetBoneTransform(elbow);
            var hand = animator.GetBoneTransform(wrist);
            if (!upper || !lower || !hand) return;
            upper.rotation = Quaternion.FromToRotation(lower.position-upper.position,
                animator.transform.TransformDirection(new Vector3(side*.24f,-1,0))) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position-lower.position,
                animator.transform.TransformDirection(new Vector3(side*.07f,-1,.2f))) * lower.rotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(upper);
            PrefabUtility.RecordPrefabInstancePropertyModifications(lower);
        }

        private static void Cube(string name, Vector3 position, Vector3 scale)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = name;
            cube.transform.position = position; cube.transform.localScale = scale;
        }
    }
}
