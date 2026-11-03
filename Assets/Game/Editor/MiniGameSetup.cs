using System.Collections.Generic;
using System.IO;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Rendering;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds everything a co-op playtest needs: a networked copy of the player, a lobby to join
    /// through, a maze to be chased around, and a flat room with a mirror for looking at the body
    /// while walking.
    ///
    /// These are testbeds, not levels. The point is to put three friends and one monster inside the
    /// mechanics that already exist — locomotion, the head camera, held items, voice — and find out
    /// what breaks when there is more than one of them. Nothing here is meant to survive into the
    /// real game, so everything is generated from code and can be thrown away and rebuilt.
    ///
    /// Idempotent like everything under Dark Fantasy/*: re-running overwrites the scenes and the
    /// prefab in place.
    /// </summary>
    public static class MiniGameSetup
    {
        const string SourceScenePath = "Assets/Game/Scenes/Tests/DarkFantasy_Test.unity";
        const string PlayerPrefabPath = "Assets/Game/Prefabs/NetPlayer.prefab";
        const string AsciiPrefabPath = "Assets/Game/Prefabs/AsciiRendererB1.prefab";
        const string MirrorShaderName = "DarkFantasy/PlanarMirror";
        const string MaterialFolder = "Assets/Game/Materials";

        const string LobbyScenePath = "Assets/Game/Scenes/Game/Lobby.unity";
        const string MazeScenePath = "Assets/Game/Scenes/Game/Maze.unity";
        const string PlaygroundScenePath = "Assets/Game/Scenes/Tests/Playground.unity";

        // ---------------------------------------------------------------- maze shape

        /// <summary>Cells per side. Odd numbers put the monster's start dead centre.</summary>
        const int MazeCells = 9;

        /// <summary>Metres per cell. Wide enough that the scaled-up monster fits a corridor without
        /// scraping both walls, which reads as being stuck rather than as being chased.</summary>
        const float CellSize = 4.5f;

        const float WallThickness = 0.5f;
        const float WallHeight = 4.5f;

        /// <summary>Fixed so every playtester walks the same maze and a "the exit was unreachable"
        /// report can actually be looked at.</summary>
        const int MazeSeed = 20260801;

        [MenuItem("Dark Fantasy/Minigames/Build All", priority = 50)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            BuildNetPlayerPrefab();
            BuildMazeScene();
            BuildPlaygroundScene();
            BuildLobbyScene();
            WriteBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                "[Minigames] Ready.\n"
                + "  Lobby is scene 0 — build and run it, F1 toggles the lobby panel.\n"
                + "  Host/Join enters PortalFloor; gather inside the portal to start Maze.\n"
                + "  F2 voice settings, F3 round status.");
        }

        // ================================================================ player prefab

        /// <summary>
        /// Snapshots the tuned Player out of the test scene into a network prefab. A snapshot rather
        /// than a fresh build on purpose: that Player carries hand-tuned spring numbers and a
        /// hand-placed item socket, and regenerating it from <c>Possess Player Zombie</c> would quietly
        /// hand the playtest a different character than the one the design was signed off on.
        /// </summary>
        [MenuItem("Dark Fantasy/Minigames/Build Net Player Prefab", priority = 51)]
        public static void BuildNetPlayerPrefab()
        {
            Scene scene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
            GameObject source = GameObject.Find("Player");
            if (source == null)
            {
                Debug.LogError($"[Minigames] No 'Player' in {SourceScenePath}; nothing to snapshot.");
                return;
            }

            var copy = Object.Instantiate(source);
            copy.name = "NetPlayer";

            // The prefab's own transform is where every client's body materialises before the game
            // places it. Origin, not wherever the test scene happened to park the player.
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Bench-only rigs. Left on, DebugMover's autopilot fights the real input every frame and
            // the probes spam a console that four people are trying to read errors out of.
            Strip<DebugMover>(copy);
            Strip<BenchProbe>(copy);
            Strip<CameraProbe>(copy);
            Strip<AnimationTester>(copy);

            // The human controller rides along disabled — same contract as PlayerZombieSetup keeps.
            var human = copy.GetComponent<FirstPersonController>();
            if (human != null) human.enabled = false;

            var netObject = Ensure<NetworkObject>(copy);
            netObject.AlwaysReplicateAsRoot = true;

            var transform = Ensure<NetworkTransform>(copy);
            transform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            transform.Interpolate = true;
            transform.SyncPositionX = transform.SyncPositionY = transform.SyncPositionZ = true;

            // Only yaw. The body never pitches or rolls — pitch belongs to the head camera and is
            // the owner's alone — and syncing all three would replicate the rig's own procedural
            // lean back and forth over the wire for nothing.
            transform.SyncRotAngleX = transform.SyncRotAngleZ = false;
            transform.SyncRotAngleY = true;

            // Scale is a LOCAL decision: NetPlayer scales the monster up from a replicated role, so
            // every machine arrives at the same size without the number ever being sent. Syncing it
            // as well would have the two systems fight over the same three floats.
            transform.SyncScaleX = transform.SyncScaleY = transform.SyncScaleZ = false;

            Ensure<RemoteLocomotionSource>(copy);
            Ensure<NetPlayer>(copy);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(PlayerPrefabPath)));
            PrefabUtility.SaveAsPrefabAsset(copy, PlayerPrefabPath);
            Object.DestroyImmediate(copy);

            // The snapshot must not leave the source scene dirty — it was only ever read.
            EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
            Debug.Log($"[Minigames] Net player prefab written to {PlayerPrefabPath}",
                AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
        }

        // ================================================================ lobby

        [MenuItem("Dark Fantasy/Minigames/Build Lobby Scene", priority = 52)]
        public static void BuildLobbyScene()
        {
            Scene scene = NewScene();

            Material floor = Mat("Floor", new Color(0.14f, 0.14f, 0.16f), 0.9f);
            Material stone = Mat("Stone", new Color(0.22f, 0.21f, 0.24f), 0.85f);

            Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f), floor);
            Box("Wall_N", new Vector3(0f, 3f, 12f), new Vector3(24f, 7f, 1f), stone);
            Box("Wall_S", new Vector3(0f, 3f, -12f), new Vector3(24f, 7f, 1f), stone);
            Box("Wall_E", new Vector3(12f, 3f, 0f), new Vector3(1f, 7f, 24f), stone);
            Box("Wall_W", new Vector3(-12f, 3f, 0f), new Vector3(1f, 7f, 24f), stone);
            Box("Monolith", new Vector3(0f, 3f, 0f), new Vector3(2f, 6f, 2f), stone);

            Atmosphere();
            Torch(new Vector3(-6f, 2.6f, 6f));
            Torch(new Vector3(6f, 2.6f, -6f));

            // The lobby has no player: nobody spawns until the host loads a game scene, so this
            // camera is the only thing looking at anything while people type join codes.
            var view = new GameObject("LobbyCamera");
            view.tag = "MainCamera";
            view.transform.SetPositionAndRotation(new Vector3(0f, 4.5f, -9f), Quaternion.Euler(12f, 0f, 0f));
            var camera = view.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 120f;
            camera.backgroundColor = Color.black;
            view.AddComponent<AudioListener>();

            NetworkManagerObject(gameScene: "Maze", approveConnections: false);
            Ascii();

            Save(scene, LobbyScenePath);
        }

        // ================================================================ maze

        [MenuItem("Dark Fantasy/Minigames/Build Maze Scene", priority = 53)]
        public static void BuildMazeScene()
        {
            Scene scene = NewScene();

            Material floorMat = Mat("Floor", new Color(0.14f, 0.14f, 0.16f), 0.9f);
            Material wallMat = Mat("Stone", new Color(0.22f, 0.21f, 0.24f), 0.85f);
            Material exitMat = Mat("Ember", new Color(0.42f, 0.16f, 0.09f), 0.6f);

            float span = MazeCells * CellSize;
            float half = span * 0.5f;

            Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(span + 4f, 1f, span + 4f), floorMat);

            var maze = Maze.Carve(MazeCells, MazeCells, MazeSeed);
            var walls = new GameObject("Walls");
            int index = 0;

            // Every wall is one box. Two hundred boxes is nothing for a machine that renders this
            // scene through a full-screen ASCII pass anyway, and a mesh-combining step would be one
            // more thing to debug the first time a corridor comes out sealed.
            foreach (var segment in maze.Segments(CellSize, WallThickness, half))
            {
                var box = Box($"Wall_{index:000}", segment.Center + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(segment.Size.x, WallHeight, segment.Size.y), wallMat);
                box.transform.SetParent(walls.transform, true);
                index++;
            }

            // The way out: the exit cell's outer wall is already missing (Maze.Carve opens it), so
            // this is just the trigger and something bright to run towards.
            Vector3 exitAt = maze.ExitMouth(CellSize, half);
            var frame = Box("ExitFrame", exitAt + Vector3.up * (WallHeight * 0.5f),
                new Vector3(CellSize * 0.8f, 0.35f, 0.35f), exitMat);
            frame.transform.rotation = maze.ExitRotation;

            var beacon = new GameObject("ExitLight").AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.color = new Color(0.45f, 1f, 0.6f);
            beacon.intensity = 6f;
            beacon.range = 14f;
            beacon.transform.position = exitAt + Vector3.up * 2.2f;

            var zone = new GameObject("EscapeZone");
            zone.transform.position = exitAt + maze.ExitOutward * (CellSize * 0.6f) + Vector3.up * 1.5f;
            var trigger = zone.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(CellSize, 4f, CellSize);
            zone.AddComponent<EscapeZone>();

            Atmosphere();

            // A handful of dim lamps so the maze is navigable at all. The monster's red lantern has
            // to stay the brightest thing in it — that is the entire read.
            var random = new System.Random(MazeSeed);
            for (int i = 0; i < 8; i++)
            {
                Torch(new Vector3(
                    (float)(random.NextDouble() * span - half),
                    3.4f,
                    (float)(random.NextDouble() * span - half)), intensity: 1.6f, range: 9f);
            }

            var game = new GameObject("MazeGame");
            var rules = game.AddComponent<MazeGame>();
            game.AddComponent<NetworkObject>();

            var spawns = new GameObject("Spawns");
            var monsterSpawn = Point(spawns.transform, "Monster", maze.CellCenter(MazeCells / 2, MazeCells / 2, CellSize, half));

            var survivorSpawns = new List<Transform>();
            foreach (var cell in maze.FarCorners())
            {
                survivorSpawns.Add(Point(spawns.transform, $"Survivor_{survivorSpawns.Count}",
                    maze.CellCenter(cell.x, cell.y, CellSize, half)));
            }

            var so = new SerializedObject(rules);
            so.FindProperty("monsterSpawn").objectReferenceValue = monsterSpawn;
            SerializedProperty list = so.FindProperty("survivorSpawns");
            list.arraySize = survivorSpawns.Count;
            for (int i = 0; i < survivorSpawns.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = survivorSpawns[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            NetworkManagerObject(gameScene: "Maze", approveConnections: false);
            Ascii();

            Save(scene, MazeScenePath);
        }

        // ================================================================ playground

        [MenuItem("Dark Fantasy/Minigames/Build Playground Scene", priority = 54)]
        public static void BuildPlaygroundScene()
        {
            Scene scene = NewScene();

            Material floorMat = Mat("Floor", new Color(0.14f, 0.14f, 0.16f), 0.9f);
            Material stone = Mat("Stone", new Color(0.22f, 0.21f, 0.24f), 0.85f);

            Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f), floorMat);
            Box("Wall_N", new Vector3(0f, 4f, 20f), new Vector3(40f, 9f, 1f), stone);
            Box("Wall_S", new Vector3(0f, 4f, -20f), new Vector3(40f, 9f, 1f), stone);
            Box("Wall_E", new Vector3(20f, 4f, 0f), new Vector3(1f, 9f, 40f), stone);
            Box("Wall_W", new Vector3(-20f, 4f, 0f), new Vector3(1f, 9f, 40f), stone);

            // Stairs, a ramp and a ledge: the three things that have ever broken this locomotion.
            var steps = new GameObject("Stairs");
            for (int i = 0; i < 8; i++)
            {
                var step = Box($"Step_{i:00}", new Vector3(-10f, 0.15f + i * 0.3f, -6f + i * 0.8f),
                    new Vector3(4f, 0.3f, 0.8f), stone);
                step.transform.SetParent(steps.transform, true);
            }

            var ramp = Box("Ramp", new Vector3(10f, 1.2f, -4f), new Vector3(4f, 0.4f, 10f), stone);
            ramp.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);

            // Kept off the north-south centre line: the mirror is on the north wall and a prop in
            // front of it makes the one instrument in this room useless from anywhere in the middle.
            Box("Ledge", new Vector3(-15f, 1.5f, 8f), new Vector3(8f, 3f, 4f), stone);
            Box("Pillar", new Vector3(7f, 2f, 2f), new Vector3(1f, 4f, 1f), stone);

            BuildMirror(new Vector3(0f, 4f, 19.3f), Quaternion.Euler(0f, 180f, 0f), new Vector2(16f, 8f));

            // Brighter and barely foggy, unlike every other scene in this project. This room exists
            // to LOOK at things — the gait in the mirror, where a foot lands on a step — and the
            // game's real darkness hides exactly what it is here to show.
            Atmosphere(fogDensity: 0.004f, ambient: new Color(0.26f, 0.26f, 0.31f), sunIntensity: 0.9f);
            Torch(new Vector3(-8f, 3.2f, 8f), intensity: 4.5f, range: 18f);
            Torch(new Vector3(8f, 3.2f, 8f), intensity: 4.5f, range: 18f);
            Torch(new Vector3(0f, 3.2f, -10f), intensity: 4.5f, range: 18f);

            // Aimed at whoever stands in front of the glass, so the body reads in the reflection
            // instead of being a silhouette.
            Torch(new Vector3(0f, 5f, 14f), intensity: 5f, range: 16f);

            // Same round rules as the maze, minus an exit: handy for chasing each other around the
            // props, and it is also what scatters people off the spawn point.
            var game = new GameObject("MazeGame");
            var rules = game.AddComponent<MazeGame>();
            game.AddComponent<NetworkObject>();

            var spawns = new GameObject("Spawns");
            var monsterSpawn = Point(spawns.transform, "Monster", new Vector3(0f, 0f, -14f));
            var survivorSpawns = new[]
            {
                Point(spawns.transform, "Survivor_0", new Vector3(-12f, 0f, 6f)),
                Point(spawns.transform, "Survivor_1", new Vector3(12f, 0f, 6f)),
                Point(spawns.transform, "Survivor_2", new Vector3(-12f, 0f, -8f)),
                Point(spawns.transform, "Survivor_3", new Vector3(12f, 0f, -8f)),
            };

            var so = new SerializedObject(rules);
            so.FindProperty("monsterSpawn").objectReferenceValue = monsterSpawn;
            SerializedProperty list = so.FindProperty("survivorSpawns");
            list.arraySize = survivorSpawns.Length;
            for (int i = 0; i < survivorSpawns.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = survivorSpawns[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            NetworkManagerObject(gameScene: "Playground", approveConnections: false);
            Ascii();

            Save(scene, PlaygroundScenePath);
        }

        /// <summary>
        /// A wall-sized mirror. There is no third-person camera in this game, so this is the only
        /// place anyone gets to look at the zombie they are driving — which makes it the single most
        /// useful object in the testbed, not decoration.
        /// </summary>
        static void BuildMirror(Vector3 position, Quaternion rotation, Vector2 size)
        {
            var material = MirrorMaterial();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "HugeMirror";
            quad.transform.SetPositionAndRotation(position, rotation);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;

            // A quad's collider would let the player walk into the glass and clip the near plane.
            // The wall behind it already stops them.
            Object.DestroyImmediate(quad.GetComponent<Collider>());

            quad.AddComponent<PlanarMirror>();

            // A frame, so the mirror reads as an object rather than a hole in the wall.
            Material trim = Mat("Ember", new Color(0.42f, 0.16f, 0.09f), 0.6f);
            var frame = new GameObject("MirrorFrame");
            frame.transform.SetPositionAndRotation(position, rotation);
            Box("Frame_T", position + rotation * new Vector3(0f, size.y * 0.5f, 0.1f),
                new Vector3(size.x + 0.6f, 0.3f, 0.3f), trim).transform.SetParent(frame.transform, true);
            Box("Frame_B", position + rotation * new Vector3(0f, -size.y * 0.5f, 0.1f),
                new Vector3(size.x + 0.6f, 0.3f, 0.3f), trim).transform.SetParent(frame.transform, true);
        }

        static Material MirrorMaterial()
        {
            string path = $"{MaterialFolder}/Mirror.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find(MirrorShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Minigames] Shader '{MirrorShaderName}' not found — mirror will be pink.");
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Directory.CreateDirectory(Path.GetFullPath(MaterialFolder));
            var material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ================================================================ shared pieces

        /// <summary>
        /// The NetworkManager every scene needs, wired to the net player prefab. It lives in each
        /// scene rather than in a DontDestroyOnLoad bootstrap because NGO's scene manager expects to
        /// own the transition, and a manager that survives the lobby would try to load the lobby's
        /// own copy of itself on the way into the game.
        /// </summary>
        static void NetworkManagerObject(string gameScene, bool approveConnections)
        {
            var go = new GameObject("NetworkManager");
            var manager = go.AddComponent<NetworkManager>();
            var transport = go.AddComponent<UnityTransport>();

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (player == null)
            {
                Debug.LogWarning(
                    $"[Minigames] {PlayerPrefabPath} missing — run Build Net Player Prefab first. "
                    + "The scene is written anyway, with no player prefab wired.");
            }

            var so = new SerializedObject(manager);
            so.FindProperty("NetworkConfig.PlayerPrefab").objectReferenceValue = player;
            so.FindProperty("NetworkConfig.ConnectionApproval").boolValue = approveConnections;
            so.FindProperty("NetworkConfig.EnableSceneManagement").boolValue = true;
            so.FindProperty("NetworkConfig.NetworkTransport").objectReferenceValue = transport;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The lobby object bootstraps itself at runtime; all it needs from the scene is to be
            // told which scene the host's Start button loads.
            var hint = new GameObject("LobbyDefaults").AddComponent<LobbySceneDefault>();
            hint.sceneName = gameScene;
        }

        static void Ascii()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AsciiPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[Minigames] {AsciiPrefabPath} missing — scene gets no ASCII pass.");
                return;
            }

            // Always the prefab, never a hand-added AsciiRuntimeController: a fresh component carries
            // field defaults, and those are a different render, not a milder one. See AGENTS.md.
            PrefabUtility.InstantiatePrefab(prefab);
        }

        static void Atmosphere(float fogDensity = 0.03f, Color? ambient = null, float sunIntensity = 0.3f)
        {
            var sun = new GameObject("Moonlight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.55f, 0.62f, 0.85f);
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, 210f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient ?? new Color(0.05f, 0.05f, 0.08f);
            RenderSettings.fog = false; // Common ASCII camera pass owns cold depth fog.
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.04f, 0.04f, 0.06f);
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.skybox = null;
        }

        static void Torch(Vector3 position, float intensity = 3.5f, float range = 12f)
        {
            var torch = new GameObject("Torch").AddComponent<Light>();
            torch.type = LightType.Point;
            torch.color = new Color(1f, 0.55f, 0.22f);
            torch.intensity = intensity;
            torch.range = range;
            torch.shadows = LightShadows.None;
            torch.transform.position = position;
        }

        static Transform Point(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        static GameObject Box(string name, Vector3 position, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        static Material Mat(string name, Color color, float smoothnessInverse)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Directory.CreateDirectory(Path.GetFullPath(MaterialFolder));
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", Mathf.Clamp01(1f - smoothnessInverse));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Scene NewScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        static void Save(Scene scene, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Minigames] {path}");
        }

        static T Ensure<T>(GameObject go) where T : Component
        {
            var found = go.GetComponent<T>();
            return found != null ? found : go.AddComponent<T>();
        }

        static void Strip<T>(GameObject go) where T : Component
        {
            foreach (var found in go.GetComponentsInChildren<T>(true))
            {
                Object.DestroyImmediate(found);
            }
        }

        /// <summary>
        /// Lobby first: a build opens scene 0, and the lobby is the only scene that means anything
        /// without a session. The old test scene stays in the list so the movement testbed is still
        /// one dropdown away in a build.
        /// </summary>
        [MenuItem("Dark Fantasy/Minigames/Write Build Settings", priority = 55)]
        public static void WriteBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(LobbyScenePath, true),
                new EditorBuildSettingsScene("Assets/Game/Scenes/Game/PortalFloor.unity", true),
                new EditorBuildSettingsScene(MazeScenePath, true),
                new EditorBuildSettingsScene(PlaygroundScenePath, true),
                new EditorBuildSettingsScene(SourceScenePath, true),
            };

            Debug.Log("[Minigames] Build settings: Lobby, PortalFloor, Maze, Playground, DarkFantasy_Test.");
        }
    }
}
