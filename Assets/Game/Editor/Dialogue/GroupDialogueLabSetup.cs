using System.Linq;
using DarkFantasy.Dialogue;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class GroupDialogueLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/GroupDialogueLab.unity";

        [MenuItem("Dark Fantasy/Dialogue/Build Group Dialogue Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[DarkFantasy] Stop Play before building the dialogue lab."); return; }
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.PlayerPath);
            if (player == null) { Debug.LogError("[DarkFantasy] Missing " + NetworkEquipmentSetup.PlayerPath + "; run Dark Fantasy/Equipment/Install Network Equipment first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!DialogueSpeech.UsesDialogueFont)
                Debug.LogWarning("[DarkFantasy] Resources/Fonts/DialogueInter is not imported yet; dialogue text falls back to the built-in font until Unity imports Assets/Game/Art/Fonts/Resources/Fonts/DialogueInter.ttf.");

            // Rebuilding overwrites the same file, so the command is idempotent.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var netGo = new GameObject("NetworkManager");
            var manager = netGo.AddComponent<NetworkManager>();
            if (manager.NetworkConfig == null) manager.NetworkConfig = new NetworkConfig(); // not created yet when the editor has not run OnValidate
            manager.NetworkConfig.NetworkTransport = netGo.AddComponent<UnityTransport>();
            manager.NetworkConfig.PlayerPrefab = player;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.AddNetworkPrefab(player);

            // A dark, neutral room close to the game's "Ashen Night" mood: dim floor, dark flat ambient, one warm light.
            // Only scene-local environment values are set; no render pipeline or grading setting is touched.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.07f, .07f, .09f);
            RenderSettings.fog = false;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "Floor"; floor.transform.localScale = Vector3.one * 3f;
            var floorRenderer = floor.GetComponent<Renderer>(); floorRenderer.sharedMaterial = new Material(floorRenderer.sharedMaterial) { color = new Color(.12f, .115f, .11f) };
            var light = new GameObject("Warm light").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = .9f; light.color = new Color(1f, .78f, .55f); light.transform.rotation = Quaternion.Euler(48f, 155f, 0f);
            var camera = new GameObject("Offline Preview").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.04f, .04f, .05f);
            camera.transform.position = new Vector3(0f, 3f, -4f); camera.transform.LookAt(new Vector3(0f, 1f, 7f));

            // The players spawn near the origin; the NPCs stand several metres ahead so both are visible from the start.
            var groupNpc = MakeNpc("Страж ворот (Group)", "Страж ворот\nгруппа", new Vector3(2.5f, 1f, 8f), new Color(.7f, .35f, .3f));
            var soloNpc = MakeNpc("Старый привратник (Solo)", "Привратник\nсоло", new Vector3(-2.5f, 1f, 8f), new Color(.35f, .5f, .7f));
            var groupSource = groupNpc.AddComponent<DialogueSource>();
            var soloSource = soloNpc.AddComponent<DialogueSource>();
            Set(groupSource, so => { so.FindProperty("sourceId").stringValue = GroupDialogueLabSamples.GroupSourceId; so.FindProperty("speakerName").stringValue = "Страж ворот"; so.FindProperty("startRadius").floatValue = 6f; });
            Set(soloSource, so => { so.FindProperty("sourceId").stringValue = GroupDialogueLabSamples.SoloSourceId; so.FindProperty("speakerName").stringValue = "Старый привратник"; so.FindProperty("startRadius").floatValue = 6f; });

            var director = EnsureDirector(scene);
            var lab = new GameObject("Group Dialogue Lab Controls").AddComponent<GroupDialogueLab>();
            Set(lab, so =>
            {
                so.FindProperty("groupSource").objectReferenceValue = groupSource;
                so.FindProperty("soloSource").objectReferenceValue = soloSource;
                so.FindProperty("previewCamera").objectReferenceValue = camera;
            });

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) { Debug.LogError("[DarkFantasy] Could not save " + ScenePath); return; }
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
            Debug.Log("[DarkFantasy] Group dialogue lab built at " + ScenePath + ": 2 sources (1 Group, 1 Solo), director " + (director != null ? "present" : "MISSING") + ", debug panel. Play, press Host, F near an NPC.");
        }

        /// <summary>
        /// Adds the session-level DialogueDirector (with its NetworkObject) to a scene if it has none. A scene
        /// that hosts dialogues needs exactly one; call this when authoring such a scene.
        /// </summary>
        public static DialogueDirector EnsureDirector(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var existing = root.GetComponentInChildren<DialogueDirector>(true);
                if (existing != null) return existing;
            }
            var go = new GameObject("Dialogue Director");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<NetworkObject>();
            return go.AddComponent<DialogueDirector>();
        }

        [MenuItem("Dark Fantasy/Dialogue/Add Dialogue Director To Open Scene")]
        public static void AddDirectorToActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            var director = EnsureDirector(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Dialogue Director ready in scene '" + scene.name + "' (" + director.name + ").", director);
        }

        private static GameObject MakeNpc(string name, string caption, Vector3 position, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule); go.name = name; go.transform.position = position;
            var renderer = go.GetComponent<Renderer>(); var material = new Material(renderer.sharedMaterial) { color = color }; renderer.sharedMaterial = material;
            // About the width of the capsule (1 m), above its head, always facing the camera.
            var label = new GameObject("Name").AddComponent<TextMesh>();
            label.transform.SetParent(go.transform, false); label.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            label.text = caption; label.fontSize = 48; label.characterSize = .028f; label.anchor = TextAnchor.LowerCenter; label.alignment = TextAlignment.Center;
            label.color = new Color(.95f, .92f, .84f);
            label.gameObject.AddComponent<GroupDialogueLabBillboard>();
            return go;
        }

        private static void Set(Object target, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target); edit(so); so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
