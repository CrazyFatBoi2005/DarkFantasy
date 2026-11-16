using System.IO;
using System.Linq;
using DarkFantasy.Hints;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the necromancer hints lab scene. Everything is assembled from the runtime creation helpers and plain Inspector fields,
    /// exactly as a level designer would do it: no per-line code, no hand-made prefabs.
    /// </summary>
    public static class NecromancerHintsLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/NecromancerHintsLab.unity";
        public const string DataFolder = "Assets/Game/Data/Hints";
        private const string StonePath = "Assets/Game/Prefabs/Item_Stone.prefab";

        [MenuItem("Dark Fantasy/Hints/Build Necromancer Hints Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Hints] Stop Play before building the lab."); return; }
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.PlayerPath);
            if (player == null) { Debug.LogError("[Hints] Missing " + NetworkEquipmentSetup.PlayerPath + "; run Dark Fantasy/Equipment/Install Network Equipment first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // A rebuild overwrites the same file, so the command is idempotent. The first run creates the scene with a new GUID.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var materials = EnsureMaterials();
            // A dark neutral environment like the game's: no sky, almost no ambient. Hints are judged against warm local lamps only.
            // Only this scene's lighting is set here; render pipeline, post-processing and the palette grading are not touched.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.045f, .045f, .055f);

            var netGo = new GameObject("NetworkManager");
            var manager = netGo.AddComponent<NetworkManager>();
            if (manager.NetworkConfig == null) manager.NetworkConfig = new NetworkConfig(); // not created yet when the editor has not run OnValidate
            manager.NetworkConfig.NetworkTransport = netGo.AddComponent<UnityTransport>();
            manager.NetworkConfig.PlayerPrefab = player;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.AddNetworkPrefab(player);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "Floor";
            floor.transform.position = new Vector3(0, 0, 15); floor.transform.localScale = new Vector3(10, 1, 8);
            floor.GetComponent<Renderer>().sharedMaterial = materials.floor;
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = .22f; light.color = new Color(.6f, .65f, .78f); light.transform.rotation = Quaternion.Euler(50f, 155f, 0f); light.shadows = LightShadows.None;
            var camera = new GameObject("Offline Preview").AddComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.02f, .02f, .025f);
            camera.transform.position = new Vector3(0f, 6f, -8f); camera.transform.LookAt(new Vector3(0f, 1f, 12f));

            var root = new GameObject("Hints").transform;
            var directorGo = new GameObject("Hint Director"); directorGo.transform.SetParent(root, false);
            directorGo.AddComponent<NetworkObject>();
            directorGo.AddComponent<HintDirector>();

            BuildPersonalZone(root, materials);
            BuildTeamZone(root, materials);
            BuildHatchZone(root, materials);
            PlaceStones();

            var controls = new GameObject("Hints Lab Controls").AddComponent<HintsLabController>();
            Set(controls, so => so.FindProperty("previewCamera").objectReferenceValue = camera);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) { Debug.LogError("[Hints] Could not save " + ScenePath); return; }
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
            Debug.Log("[Hints] Necromancer hints lab built at " + ScenePath + ". Play, press Host (and Client in a second instance), read the instructions on screen.");
            ReportValidation();
        }

        // ------------------------------------------------------------------ zones

        private struct Mats { public Material floor, wall, plate; }

        private static Mats EnsureMaterials()
        {
            Directory.CreateDirectory(DataFolder + "/Materials");
            AssetDatabase.Refresh();
            return new Mats
            {
                floor = Material("Floor", new Color(.085f, .085f, .095f)),
                wall = Material("Wall", new Color(.16f, .15f, .14f)),
                plate = Material("Plate", new Color(.32f, .27f, .17f)),
            };
        }

        private static Material Material(string name, Color color)
        {
            string path = DataFolder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                // refresh the colour so a rebuild picks up changed lab tuning
                material.color = color; if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(material); return material;
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Block(string name, Vector3 position, Vector3 size, Material material, Transform parent, PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false);
            go.transform.position = position; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>A warm local light, like a torch. No shadows, a short range, so it only lights the thing it stands for.</summary>
        private static void Lamp(string name, Vector3 position, Transform parent, float intensity = 3.2f, float range = 8f)
        {
            var go = new GameObject("Lamp " + name); go.transform.SetParent(parent, false); go.transform.position = position;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .68f, .38f); l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        }

        private static void Plate(string name, Vector3 position, Mats m, Transform parent)
            => Block(name, position + Vector3.up * .03f, new Vector3(1.6f, .03f, 1.6f), m.plate, parent, PrimitiveType.Cylinder);

        /// <summary>Two long walls with a 3 m door between them, so nobody walks around the barrier on the open floor.</summary>
        private static void DoorWalls(string name, float x, float z, Mats m, Transform parent)
        {
            Block(name + " wall left", new Vector3(x - 8.25f, 1.5f, z), new Vector3(13f, 3f, .4f), m.wall, parent);
            Block(name + " wall right", new Vector3(x + 8.25f, 1.5f, z), new Vector3(13f, 3f, .4f), m.wall, parent);
        }

        private static void BuildPersonalZone(Transform root, Mats m)
        {
            var zone = new GameObject("Personal lesson").transform; zone.SetParent(root, false);
            Block("Raven pillar", new Vector3(-4f, .65f, 9f), new Vector3(.5f, .65f, .5f), m.wall, zone, PrimitiveType.Cylinder);
            var route = HintRavenRoute.Create("lab.route.personal",
                new[] { new Vector3(-24, 16, 30), new Vector3(-14, 10, 24), new Vector3(-7, 5, 14) },
                new Vector3(-4f, 1.3f, 9f), 146f,
                new[] { new Vector3(-4, 5, 12), new Vector3(4, 10, 24), new Vector3(18, 16, 40) }, zone);
            DoorWalls("Personal", 0f, 15f, m, zone);
            Plate("Plate personal", new Vector3(0, 0, 10), m, zone);

            Lamp("perch", new Vector3(-4f, 2.8f, 8f), zone); Lamp("plate", new Vector3(0, 2.4f, 9f), zone); Lamp("barrier", new Vector3(0, 2.8f, 12.8f), zone); Lamp("start", new Vector3(0, 2.6f, 1.5f), zone); Lamp("exit", new Vector3(0, 2.6f, 19f), zone);
            var barrier = HintBarrier.Create(HintsLabIds.PersonalBarrier, HintBarrierKind.Physical, HintAdmissionMode.Personal, new Vector3(0, 0, 15f), Quaternion.identity, new Vector3(3f, 3f, .3f), zone);
            var text = HintWorldText.Create(HintsLabIds.PlateText, "Встань на плиту — проход откроется для тебя", new Vector3(0f, 2.9f, 10f), Quaternion.identity, HintTextAnchor.Floating, 3.4f, zone);
            var signal = HintSignal.Create(HintsLabIds.ExitSignal, "lab.exit.personal", new Vector3(0, 0, 20f), HintSignalCondition.BarrierAdmitted(HintsLabIds.PersonalBarrier), zone);

            var hint = HintEncounter.Create(HintsLabIds.PersonalHint, HintAudience.Personal,
                new[] { "Ты пришёл не зря. Впереди закрытая решётка. Встань на плиту, и она пропустит тебя. Только тебя." }, route, HintArrivalMode.Flight, HintFocusMode.Free, zone);
            hint.Link(new[] { new HintTextLink { text = text, show = HintTextShowWhen.SpeechStart, hide = HintTextHideWhen.TaskDone } },
                new[] { barrier }, new[] { new HintSignalLink { signal = signal, activate = HintSignalWhen.RunStart } });
            var contact = HintEncounter.Create(HintsLabIds.ContactHint, HintAudience.Personal,
                new[] { "Решётка не пропустит тебя, пока ты не встанешь на плиту." }, route, HintArrivalMode.Flight, HintFocusMode.Free, zone);
            Set(contact, so => so.FindProperty("priority").intValue = 1);

            HintAreaTrigger.Create("Start personal hint", HintsLabIds.PersonalHint, HintTriggerAction.StartEncounter, new Vector3(0, 0, 3f), Quaternion.identity, new Vector3(8, 3, 4), HintTriggerWho.EnteringPlayer, zone);
            var plate = HintAreaTrigger.Create("Plate personal task", HintsLabIds.PersonalHint, HintTriggerAction.ReportTaskDone, new Vector3(0, 0, 10f), Quaternion.identity, new Vector3(1.6f, 2f, 1.6f), HintTriggerWho.EnteringPlayer, zone);
            Set(plate, so => so.FindProperty("oncePerPlayer").boolValue = false); // reporting the action is idempotent: the plate may be stepped on again
            HintBarrierContactTrigger.Create("Contact hint", barrier, HintsLabIds.ContactHint, zone);
        }

        private static void BuildTeamZone(Transform root, Mats m)
        {
            var zone = new GameObject("Team lesson").transform; zone.SetParent(root, false);
            const float x = 24f;
            Block("Raven pillar", new Vector3(x - 4f, .65f, 9f), new Vector3(.5f, .65f, .5f), m.wall, zone, PrimitiveType.Cylinder);
            var route = HintRavenRoute.Create("lab.route.team",
                new[] { new Vector3(x - 24, 16, 30), new Vector3(x - 14, 10, 24), new Vector3(x - 7, 5, 14) },
                new Vector3(x - 4f, 1.3f, 9f), 146f,
                new[] { new Vector3(x - 4, 5, 12), new Vector3(x + 4, 10, 24), new Vector3(x + 18, 16, 40) }, zone);
            DoorWalls("Team", x, 15f, m, zone);
            Plate("Plate team", new Vector3(x + 3f, 0, 10), m, zone);

            Lamp("perch", new Vector3(x - 4f, 2.8f, 8f), zone); Lamp("plate", new Vector3(x + 3f, 2.4f, 9f), zone); Lamp("barrier", new Vector3(x, 2.8f, 12.8f), zone); Lamp("start", new Vector3(x, 2.6f, 1.5f), zone); Lamp("exit", new Vector3(x, 2.6f, 19f), zone);
            var barrier = HintBarrier.Create(HintsLabIds.TeamBarrier, HintBarrierKind.Physical, HintAdmissionMode.Team, new Vector3(x, 0, 15f), Quaternion.identity, new Vector3(3f, 3f, .3f), zone);
            var warning = HintBarrier.Create(HintsLabIds.Warning, HintBarrierKind.Warning, HintAdmissionMode.Team, new Vector3(x, 0, 12.5f), Quaternion.identity, new Vector3(3f, 1.5f, .3f), zone);
            var text = HintWorldText.Create(HintsLabIds.TeamText, "Любой из вас может встать на плиту — решётка откроется для всех", new Vector3(x + 3f, 2.9f, 10f), Quaternion.identity, HintTextAnchor.Floating, 3.4f, zone);
            var signal = HintSignal.Create(HintsLabIds.TeamSignal, "lab.exit.team", new Vector3(x, 0, 20f), HintSignalCondition.BarrierAdmitted(HintsLabIds.TeamBarrier), zone);

            var hint = HintEncounter.Create(HintsLabIds.TeamHint, HintAudience.Team,
                new[] { "Слушайте все. Решётка впереди откроется для всей команды.", "Любой из вас может встать на плиту справа. Остальные пройдут следом." },
                route, HintArrivalMode.Flight, HintFocusMode.Staged, zone);
            hint.Link(new[] { new HintTextLink { text = text, show = HintTextShowWhen.SpeechStart, hide = HintTextHideWhen.TaskDone } },
                new[] { barrier, warning }, new[] { new HintSignalLink { signal = signal, activate = HintSignalWhen.RunStart } });
            Set(hint, so => so.FindProperty("endOnTaskDone").boolValue = true);

            HintAreaTrigger.Create("Start team hint", HintsLabIds.TeamHint, HintTriggerAction.StartEncounter, new Vector3(x, 0, 3f), Quaternion.identity, new Vector3(8, 3, 4), HintTriggerWho.WholeTeam, zone);
            var plate = HintAreaTrigger.Create("Plate team task", HintsLabIds.TeamHint, HintTriggerAction.ReportTaskDone, new Vector3(x + 3f, 0, 10f), Quaternion.identity, new Vector3(1.6f, 2f, 1.6f), HintTriggerWho.EnteringPlayer, zone);
            Set(plate, so => so.FindProperty("oncePerPlayer").boolValue = false);
        }

        private static void BuildHatchZone(Transform root, Mats m)
        {
            var zone = new GameObject("Vent hatch").transform; zone.SetParent(root, false);
            const float x = -24f;
            Block("Wall with hatch", new Vector3(x, 1.5f, 12.2f), new Vector3(7f, 3f, .8f), m.wall, zone); // 0.8 m thick: the raven body stays inside it
            Lamp("hatch", new Vector3(x, 2.4f, 9.6f), zone); Lamp("hatch front", new Vector3(x, 1.2f, 7f), zone, 2f, 6f);
            // The hatch sits on the front face of the wall (z = 11.8) and looks into the room (-Z).
            var hatch = HintVentHatch.Create("lab.hatch", new Vector3(x, 1.4f, 11.8f), Quaternion.Euler(0f, 180f, 0f), zone, 1.2f);
            var route = HintRavenRoute.Create("lab.route.hatch", new Vector3[0], hatch.BirdSpot.position, 0f, new Vector3[0], zone);
            route.UseHatch(hatch);
            HintEncounter.Create(HintsLabIds.HatchHint, HintAudience.Personal,
                new[] { "Тише. Я говорю из стены. Иди дальше прямо и не оглядывайся." }, route, HintArrivalMode.VentHatch, HintFocusMode.Free, zone);
            HintAreaTrigger.Create("Start hatch hint", HintsLabIds.HatchHint, HintTriggerAction.StartEncounter, new Vector3(x, 0, 6f), Quaternion.identity, new Vector3(6, 3, 5), HintTriggerWho.EnteringPlayer, zone);
        }

        private static void PlaceStones()
        {
            var stone = AssetDatabase.LoadAssetAtPath<GameObject>(StonePath);
            if (stone == null) { Debug.LogWarning("[Hints] " + StonePath + " not found: the lab has no throwable stones. Run Dark Fantasy/Build Stone Knockdown Test."); return; }
            var spots = new[] { new Vector3(-1.5f, .15f, 1.5f), new Vector3(1.5f, .15f, 1.5f), new Vector3(22.5f, .15f, 1.5f), new Vector3(-25.5f, .15f, 2f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(stone);
                instance.name = "Stone " + (i + 1); instance.transform.position = spots[i];
            }
        }

        // ------------------------------------------------------------------ validation after building

        private static void ReportValidation()
        {
            Physics.SyncTransforms();
            foreach (var route in Object.FindObjectsByType<HintRavenRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool hatch = route.Hatch != null;
                route.Validate(hatch ? HintArrivalMode.VentHatch : HintArrivalMode.Flight, out var report);
                Debug.Log("[Hints] " + report);
            }
            foreach (var text in Object.FindObjectsByType<HintWorldText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                text.ValidateGlyphs(out var report);
                Debug.Log("[Hints] " + report);
                if (!text.ValidateReadability(out var readability)) Debug.LogWarning("[Hints] " + readability);
                else Debug.Log("[Hints] " + readability);
            }
        }

        [MenuItem("Dark Fantasy/Hints/Validate Routes And Texts In Open Scene")]
        public static void ValidateOpenScene() => ReportValidation();

        private static void Set(Object target, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target); edit(so); so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
