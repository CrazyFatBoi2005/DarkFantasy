using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Castle;
using DarkFantasy.Equipment;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using DarkFantasy.Stealth;
using DarkFantasy.Wardrobe;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class CastleTutorialBuilder
    {
        public const string LabScenePath = "Assets/Game/Scenes/Tests/CastleTutorialLab.unity";
        public const string LabPlayerPath = SharedPlayer.Path;
        public const string NetPlayerPath = "Assets/Game/Prefabs/Player.prefab";
        private const string WatcherPlayerPath = "Assets/Game/Prefabs/Player.prefab";

        /// <summary>
        /// Creates and saves the standalone test scene (<see cref="LabScenePath"/>): the same tutorial as the hub, plus a castle area with a
        /// departure pad and a tiny sortie area with a checkpoint pad, a die pad and a succeed pad, a NetworkManager, and an on-screen Russian
        /// instruction with Host/Client buttons. The scene is built by Unity through the editor API (new scene, GUID from Unity); building
        /// again overwrites the same asset and keeps its GUID.
        /// </summary>
        [MenuItem("Dark Fantasy/Castle/Build Tutorial Lab Scene")]
        public static void BuildLab()
        {
            if (Application.isPlaying) throw new System.InvalidOperationException("Stop Play before building the lab.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var player = LoadOrBuildLabPlayer(out bool composite);
            var caps = CastleCapabilities.Read(AssetDatabase.GetAssetPath(player));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var context = new Ctx(caps, Vector3.zero, lab: true);
            var castleAnchor = new GameObject("Castle Return Point").transform;
            context.ReturnPoint = castleAnchor;
            var root = Build(context);
            castleAnchor.SetParent(root.transform, false);
            CastleDialogueWiring.Wire();   // dialogue source on the hall anchor, dialogue director, exit waits for the dialogue: complete after one command

            var lab = new GameObject("Castle Lab");
            var labCtx = context;
            BuildLabAreas(labCtx, lab.transform, castleAnchor, out var departPad, out var checkpointPad, out var diePad, out var succeedPad, out var castleReturn, out var sortieSpawn);
            var sortie = lab.AddComponent<CastleLabSortie>();
            SetRef(sortie, "departPad", departPad); SetRef(sortie, "checkpointPad", checkpointPad);
            SetRef(sortie, "diePad", diePad); SetRef(sortie, "succeedPad", succeedPad);
            SetRef(sortie, "castleReturn", castleReturn); SetRef(sortie, "sortieSpawn", sortieSpawn);
            lab.AddComponent<CastleLabHud>();

            var manager = new GameObject("NetworkManager").AddComponent<NetworkManager>();
            var transport = manager.gameObject.AddComponent<UnityTransport>();
            if (manager.NetworkConfig == null) manager.NetworkConfig = new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.PlayerPrefab = player;
            manager.AddNetworkPrefab(player);
            var stonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StonePrefabPath);
            if (stonePrefab != null) manager.AddNetworkPrefab(stonePrefab);   // the stone is placed in the scene; registering it keeps respawn and late join safe

            var cameraGo = new GameObject("Offline Preview");
            var camera = cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();   // the scene is never deaf before a body spawns; the lab HUD retires this camera when one does
            SetRef(lab.GetComponent<CastleLabHud>(), "previewCamera", camera);
            camera.depth = -10f; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.02f, .015f, .03f);
            cameraGo.transform.position = new Vector3(CorridorX[1] + 6f, 8f, -10f);
            cameraGo.transform.rotation = Quaternion.Euler(22f, -12f, 0f);
            // Dark like the game (palette "Ashen Night"): no sky, a very low flat ambient, warm local lights at the action points.
            RenderSettings.skybox = null; RenderSettings.sun = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.045f, .04f, .05f);
            RenderSettings.fog = false;

            // In-scene NetworkObjects get their own hash only from a SAVED scene that is in the Build Settings (NetworkObject.OnValidate needs
            // the scene's GlobalObjectId and CheckForInScenePlaced needs a build index): save, register, regenerate, verify, save again.
            EditorSceneManager.SaveScene(scene, LabScenePath);
            AddToBuildSettings(LabScenePath);
            string idProblem = FinalizeNetworkIds(scene);
            EditorSceneManager.SaveScene(scene, LabScenePath);
            AssetDatabase.SaveAssets();
            if (idProblem != null) throw new System.InvalidOperationException("[Castle] Lab scene network ids are not unique: " + idProblem);
            Debug.Log($"[DarkFantasy] Castle tutorial lab saved: {LabScenePath}. Player prefab: {AssetDatabase.GetAssetPath(player)} " +
                      (composite ? "(Watcher body with skeleton system, network layer composed by the builder: UNVERIFIED in Play)" : "(zombie NetPlayer: no skeleton system, so the disassembly obstacle is skipped and deaths are simulated)") +
                      $". Capabilities: height {caps.StandingHeight:F2}, radius {caps.Radius:F2}, walk {caps.WalkSpeed:F2}, sprint {caps.SprintSpeed:F2}, step {caps.StepHeight:F2}, jump takeoff {caps.TakeoffSpeed:F2}, gravity {caps.Gravity:F1}, gap {CastleDimensions.GapWidth(caps):F1}. {context.Pieces} pieces, {context.Obstacles.Count} obstacles.");
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void BuildLabAreas(Ctx c, Transform parent, Transform castleAnchor, out TutorialVolume depart, out TutorialVolume checkpoint,
            out TutorialVolume die, out TutorialVolume succeed, out Transform castleReturn, out Transform sortieSpawn)
        {
            var padDepart = Mat("M_CastlePadDepart", new Color(.3f, .25f, .4f), new Color(.5f, .4f, .8f));
            var padCheckpoint = Mat("M_CastlePadCheckpoint", new Color(.1f, .2f, .45f), new Color(.15f, .35f, 1f));
            var padDie = Mat("M_CastlePadDie", new Color(.45f, .06f, .05f), new Color(1f, .1f, .08f));
            var padSucceed = Mat("M_CastlePadSucceed", new Color(.1f, .4f, .12f), new Color(.2f, .9f, .25f));

            // Safe spawn: a NetworkManager spawns the player at the world origin before the controller places it. The origin lies between two
            // corridors (no floor), so a solid pad is there; a missed placement can never drop a player into the void.
            Cube(c, parent, "Lab Spawn Pad", new Vector3(0f, -.25f, 0f), new Vector3(3.6f, .5f, 3.6f), c.Floor);

            // Castle area: where the tutorial's exit leads and where a failed sortie returns.
            var castle = new GameObject("Castle Area").transform;
            castle.SetParent(parent, false);
            Cube(c, castle, "Castle Floor", new Vector3(80f, -.25f, 4f), new Vector3(24f, .5f, 30f), c.Floor);
            Cube(c, castle, "Castle Wall West", new Vector3(67.8f, 2f, 4f), new Vector3(.4f, 4f, 30f), c.Stone);
            Cube(c, castle, "Castle Wall East", new Vector3(92.2f, 2f, 4f), new Vector3(.4f, 4f, 30f), c.Stone);
            Cube(c, castle, "Castle Wall South", new Vector3(80f, 2f, -11.2f), new Vector3(24.8f, 4f, .4f), c.Stone);
            Cube(c, castle, "Castle Wall North", new Vector3(80f, 2f, 19.2f), new Vector3(24.8f, 4f, .4f), c.Stone);
            castleAnchor.position = c.Root.position + new Vector3(80f, .15f, -6f);
            castleAnchor.rotation = Quaternion.identity;
            castleReturn = Anchor(castle, "Castle Return", new Vector3(80f, .15f, -6f));
            Disc(c, castle, "Depart Pad", new Vector3(80f, .03f, 12f), 2.6f, .06f, padDepart, false);
            depart = Vol(castle, "Depart Volume", new Vector3(80f, 1.5f, 12f), new Vector3(5f, 3f, 5f));
            AddLight(castle, "Castle Light A", new Vector3(76f, 3.4f, 0f), Warm, 14f, 3f);
            AddLight(castle, "Castle Light B", new Vector3(84f, 3.4f, 12f), Violet, 12f, 3f);

            // Sortie area: stands in for a level.
            var sortie = new GameObject("Sortie Area").transform;
            sortie.SetParent(parent, false);
            Cube(c, sortie, "Sortie Floor", new Vector3(140f, -.25f, 4f), new Vector3(34f, .5f, 30f), c.Floor);
            Cube(c, sortie, "Sortie Wall West", new Vector3(122.8f, 2f, 4f), new Vector3(.4f, 4f, 30f), c.Stone);
            Cube(c, sortie, "Sortie Wall East", new Vector3(157.2f, 2f, 4f), new Vector3(.4f, 4f, 30f), c.Stone);
            Cube(c, sortie, "Sortie Wall South", new Vector3(140f, 2f, -11.2f), new Vector3(34.8f, 4f, .4f), c.Stone);
            Cube(c, sortie, "Sortie Wall North", new Vector3(140f, 2f, 19.2f), new Vector3(34.8f, 4f, .4f), c.Stone);
            sortieSpawn = Anchor(sortie, "Sortie Spawn", new Vector3(130f, .15f, -6f));
            Disc(c, sortie, "Checkpoint Pad", new Vector3(132f, .03f, 8f), 2.2f, .06f, padCheckpoint, false);
            checkpoint = Vol(sortie, "Checkpoint Volume", new Vector3(132f, 1.5f, 8f), new Vector3(4.4f, 3f, 4.4f));
            Disc(c, sortie, "Die Pad", new Vector3(140f, .03f, 8f), 2.2f, .06f, padDie, false);
            die = Vol(sortie, "Die Volume", new Vector3(140f, 1.5f, 8f), new Vector3(4.4f, 3f, 4.4f));
            Disc(c, sortie, "Succeed Pad", new Vector3(148f, .03f, 8f), 2.2f, .06f, padSucceed, false);
            succeed = Vol(sortie, "Succeed Volume", new Vector3(148f, 1.5f, 8f), new Vector3(4.4f, 3f, 4.4f));
            AddLight(sortie, "Checkpoint Light", new Vector3(132f, 3f, 8f), new Color(.2f, .4f, 1f), 9f, 3f);
            AddLight(sortie, "Die Light", new Vector3(140f, 3f, 8f), new Color(1f, .15f, .1f), 9f, 3f);
            AddLight(sortie, "Succeed Light", new Vector3(148f, 3f, 8f), new Color(.2f, 1f, .3f), 9f, 3f);
            AddLight(sortie, "Sortie Light", new Vector3(130f, 3.4f, -4f), Warm, 14f, 3f);
        }

        // ------------------------------------------------------------------ lab player

        /// <summary>
        /// The lab's networked player. The project has no networked Watcher body yet (the hub player is the zombie NetPlayer without the skeleton
        /// system), so the lab composes one: a variant of the single-player Watcher prefab (which has the skeleton system, stealth target and the
        /// item and inspection components) plus the network layer of the zombie player (NetworkObject, owner-authoritative transform, NetPlayer,
        /// NetworkEquipment with the same catalog and visuals). It is never written over the shared prefabs. If anything is missing the zombie
        /// NetPlayer is used and the lab says which obstacles will then be skipped.
        /// </summary>
        private static GameObject LoadOrBuildLabPlayer(out bool composite)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(LabPlayerPath);
            if (existing != null) { composite = true; return existing; }
            var zombie = AssetDatabase.LoadAssetAtPath<GameObject>(NetPlayerPath);
            composite = false;
            var watcher = AssetDatabase.LoadAssetAtPath<GameObject>(WatcherPlayerPath);
            if (watcher == null || zombie == null) return zombie;
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var catalog = ReadCatalog(zombie);
                var visuals = ReadVisuals(zombie);
                if (catalog == null) throw new System.InvalidOperationException("The zombie player has no equipment catalog to copy.");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(watcher, preview);
                instance.name = "CastleLabPlayer";
                if (instance.GetComponent<NetworkObject>() == null) instance.AddComponent<NetworkObject>();
                var sync = instance.GetComponent<NetworkTransform>();
                if (sync == null) sync = instance.AddComponent<NetworkTransform>();
                sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
                if (instance.GetComponent<NetPlayer>() == null) instance.AddComponent<NetPlayer>();
                NetworkEquipmentSetup.ConfigurePlayer(instance, catalog, visuals, true);
                var prefab = PrefabUtility.SaveAsPrefabAsset(instance, LabPlayerPath);
                AssetDatabase.SaveAssets();
                composite = prefab != null;
                return prefab != null ? prefab : zombie;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Castle] Could not compose the lab player (" + e.Message + "); using the zombie NetPlayer. Skeleton obstacle and real death will be unavailable in the lab.");
                AssetDatabase.DeleteAsset(LabPlayerPath);
                return zombie;
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static EquipmentCatalog ReadCatalog(GameObject prefab)
        {
            var network = prefab.GetComponent<NetworkEquipment>();
            if (network == null) return null;
            return new SerializedObject(network).FindProperty("catalog").objectReferenceValue as EquipmentCatalog;
        }

        private static WardrobeItem[] ReadVisuals(GameObject prefab)
        {
            var view = prefab.GetComponent<EquipmentVisuals>();
            if (view == null) return new WardrobeItem[0];
            var array = new SerializedObject(view).FindProperty("appearances");
            var list = new List<WardrobeItem>();
            for (int i = 0; i < array.arraySize; i++) if (array.GetArrayElementAtIndex(i).objectReferenceValue is WardrobeItem item) list.Add(item);
            return list.ToArray();
        }
    }

    /// <summary>Measures what the player body can do from a player prefab, so obstacle sizes follow the real locomotion, jump, crouch and throw code.</summary>
    public static class CastleCapabilities
    {
        public static PlayerCapabilities Read(string prefabPath)
        {
            var caps = PlayerCapabilities.Fallback;
            caps.WorldGravity = Mathf.Abs(Physics.gravity.y);
            GameObject contents = null;
            try
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return caps;
                contents = PrefabUtility.LoadPrefabContents(prefabPath);
                var scale = contents.transform.lossyScale;
                var controller = contents.GetComponent<CharacterController>();
                if (controller != null)
                {
                    caps.StandingHeight = controller.height * Mathf.Abs(scale.y);
                    caps.Radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                    caps.StepHeight = controller.stepOffset * Mathf.Abs(scale.y);
                }
                var mover = contents.GetComponent<PlayerBodyMover>();
                if (mover != null)
                {
                    // The stored rig measurement of a prefab that never ran can be empty; measure it as the game does, or the speeds are a default stride's.
                    if (!mover.Metrics.IsValid) mover.MeasureForTools();
                    caps.WalkSpeed = mover.WalkSpeed; caps.SprintSpeed = mover.SprintSpeed; caps.TakeoffSpeed = mover.TakeoffSpeed;
                    // The mover replaces the controller's step offset every frame with its own rule; the prefab's stored value is not what plays.
                    caps.StepHeight = Mathf.Max(caps.StepHeight, mover.RuntimeStepHeight);
                    var gravity = new SerializedObject(mover).FindProperty("gravity");
                    if (gravity != null) caps.Gravity = Mathf.Abs(gravity.floatValue);
                    if (mover.Metrics.IsValid) caps.EyeHeight = mover.Metrics.Height * .93f;
                }
                else caps.EyeHeight = caps.StandingHeight * .9f;
                var hands = contents.GetComponent<ItemHands>();
                if (hands != null)
                {
                    caps.ThrowSpeed = hands.MaximumThrowSpeed;
                    var elevation = new SerializedObject(hands).FindProperty("throwElevationDegrees");
                    if (elevation != null) caps.ThrowElevationDegrees = elevation.floatValue;
                }
                caps.CrawlRatio = ReadCrouchRatio(caps.CrawlRatio);
            }
            catch (System.Exception e) { Debug.LogWarning("[Castle] Could not measure the player prefab (" + e.Message + "); using fallback capabilities."); caps = PlayerCapabilities.Fallback; caps.WorldGravity = Mathf.Abs(Physics.gravity.y); }
            finally { if (contents != null) PrefabUtility.UnloadPrefabContents(contents); }
            if (!caps.IsSane)
            {
                Debug.LogWarning("[Castle] Measured player capabilities are not sane (" + JsonUtility.ToJson(caps) + "); using fallback values.");
                caps = PlayerCapabilities.Fallback; caps.WorldGravity = Mathf.Abs(Physics.gravity.y);
            }
            return caps;
        }

        private static float ReadCrouchRatio(float fallback)
        {
            var temp = new GameObject("Crawl probe");
            try
            {
                var crawl = temp.AddComponent<CrawlCapsule>();     // RequireComponent brings the CharacterController
                var ratio = new SerializedObject(crawl).FindProperty("crouchHeightRatio");
                return ratio != null ? ratio.floatValue : fallback;
            }
            finally { Object.DestroyImmediate(temp); }
        }
    }
}
