using System;
using System.IO;
using System.Linq;
using DarkFantasy.Equipment;
using DarkFantasy.Net;
using DarkFantasy.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    /// <summary>Reproducible validation of the real lobby-to-hub path, without test inventory.</summary>
    [InitializeOnLoad]
    public static class EquipmentHudLiveValidation
    {
        private const string PendingKey = "DarkFantasy.EquipmentHudLiveValidation.Pending";
        private const string StageKey = "DarkFantasy.EquipmentHudLiveValidation.Stage";
        private const string FarmKey = "DarkFantasy.EquipmentHudLiveValidation.Farm";
        private const string FarmPath = "Assets/Game/Scenes/FranksFarm.unity";
        private static double deadline, next;
        private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "output/ui-windows/live-validation");
        private static double testStartAt, hubStartAt, stateAt;
        private static DateTime captureStartedAt;
        private static double gameplayCaptureAt;
        private static string gameplayCaptureName;
        private static bool testsPending, ownTestsRunning;
        private static TestRunnerApi testApi;
        private static PlayerEquipmentPanel panel;
        private static GameObject farmActor;
        private static GameObject CurrentActor => SessionState.GetBool(FarmKey, false)
            ? farmActor : NetPlayer.Local != null ? NetPlayer.Local.gameObject : null;
        public static void RunTestsAndOpen()
        {
            Directory.CreateDirectory(Output);
            testsPending = true;
            testStartAt = Math.Max(35, EditorApplication.timeSinceStartup + 2);
            Debug.Log("[EquipmentLiveValidation] Waiting for editor startup services before native tests.");
        }
        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor value) { }
            public void TestStarted(ITestAdaptor value) { }
            public void TestFinished(ITestResultAdaptor value) { }
            public void RunFinished(ITestResultAdaptor value)
            {
                if (!ownTestsRunning) return;
                ownTestsRunning = false;
                TestRunnerApi.SaveResultToFile(value, Path.Combine(Output, "native-tests.xml"));
                Debug.Log("[EquipmentLiveValidation] Native tests finished: " + value.ResultState);
                if (value.TestStatus == TestStatus.Passed) hubStartAt = EditorApplication.timeSinceStartup + 2;
            }
        }
        private static EquipmentWorldView world;
        static EquipmentHudLiveValidation() { EditorApplication.update += Tick; }

        [MenuItem("Dark Fantasy/UI/Validate Live Equipment HUD")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start validation outside Play Mode.");
            Debug.Log("[EquipmentLiveValidation] Opening " + (SessionState.GetBool(FarmKey, false) ? "FranksFarm with its scene skeleton." : "the real hub through Lobby."));
            Directory.CreateDirectory(Output);
            // Preserve unsaved editor work from another review before switching to the farm.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isDirty) continue;
                string name = string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name;
                if (!EditorSceneManager.SaveScene(scene, Path.Combine(Output, name + "-before-ui.unity"), true))
                    throw new IOException("Could not back up unsaved scene: " + name);
            }
            EditorSceneManager.OpenScene(SessionState.GetBool(FarmKey, false) ? FarmPath : "Assets/Game/Scenes/Game/Lobby.unity");
            if (SessionState.GetBool(FarmKey, false)) PrepareFarmRendering();
            SessionState.SetBool(PendingKey, true); SessionState.SetInt(StageKey, 0);
            var gameView = EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            gameView.Show(); gameView.maximized = true; gameView.Focus();
            EditorApplication.isPlaying = true;
        }
        [MenuItem("Dark Fantasy/UI/Validate HUD on Franks Farm")]
        public static void BeginFarm() { SessionState.SetBool(FarmKey, true); Begin(); }
        private static void ReadRequest()
        {
            string path = Path.Combine(Output, "request.txt");
            if (!File.Exists(path)) return;
            string request = File.ReadAllText(path).Trim();
            if ((EditorApplication.isCompiling || EditorApplication.isUpdating) && request != "stop") return;
            File.Delete(path);
            if (request == "tests") RunTestsAndOpen();
            else if (request == "begin") Begin();
            else if (request == "farm") BeginFarm();
            else if (request == "farm-tests") { SessionState.SetBool(FarmKey, true); RunTestsAndOpen(); }
            else if (request == "refresh") AssetDatabase.Refresh();
            else if (request == "gameplay-before" || request == "gameplay")
            {
                if (!EditorApplication.isPlaying || CurrentActor == null) throw new InvalidOperationException("Start the farm review before capturing its gameplay camera.");
                SessionState.SetBool(PendingKey, false);
                CurrentActor.GetComponent<PlayerEquipmentPanel>()?.CloseWindow();
                gameplayCaptureName = request;
                gameplayCaptureAt = EditorApplication.timeSinceStartup + 2;
            }
            else if (request == "inspect-farm")
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab");
                var rig = prefab.GetComponent<DarkFantasy.Locomotion.WatcherUhpaLocomotion>();
                var details = new System.Text.StringBuilder();
                details.AppendLine("Model: " + rig.Model.name + " / " + AssetDatabase.GetAssetPath(rig.Anatomy));
                details.AppendLine("Parent component: " + rig.Model.GetComponentInParent<DarkFantasy.Locomotion.WatcherUhpaLocomotion>());
                details.AppendLine("Parent incl inactive: " + rig.Model.GetComponentInParent<DarkFantasy.Locomotion.WatcherUhpaLocomotion>(true));
                details.AppendLine("Direct head: " + rig.ResolveBone(rig.Model, HumanBodyBones.Head));
                details.AppendLine("Resolved head: " + DarkFantasy.Locomotion.CharacterBones.Resolve(rig.Model, HumanBodyBones.Head));
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                    details.AppendLine("Transform: " + AnimationUtility.CalculateTransformPath(t, prefab.transform));
                foreach (var mapping in rig.Anatomy.Bones) details.AppendLine(mapping.Role + ": " + mapping.Path);
                File.WriteAllText(Path.Combine(Output, "farm-rig.txt"), details.ToString());
            }
            else if (request == "art") { EquipmentHudArtSetup.Apply(); RunTestsAndOpen(); }
            else if (request == "stop") { SessionState.SetBool(PendingKey, false); EditorApplication.isPlaying = false; }
        }
        [Serializable] private sealed class LiveProgress
        {
            public bool playing, compiling, updating, focused, pending, listening, hubLoaded, localPlayer, equipmentReady, hasClass, panelEnabled, panelOpen, inputBlocked, openWindows;
            public int stage, frame;
            public string scene, player, model, prefab;
        }
        private static void WriteProgress()
        {
            if (EditorApplication.timeSinceStartup < stateAt) return;
            stateAt = EditorApplication.timeSinceStartup + 2;
            var local = CurrentActor;
            var equipment = local != null ? local.GetComponent<NetworkEquipment>() : null;
            var livePanel = local != null ? local.GetComponent<PlayerEquipmentPanel>() : null;
            var manager = NetworkManager.Singleton;
            var progress = new LiveProgress
            {
                playing = EditorApplication.isPlaying, compiling = EditorApplication.isCompiling, updating = EditorApplication.isUpdating,
                focused = Application.isFocused, pending = SessionState.GetBool(PendingKey, false), stage = SessionState.GetInt(StageKey, 0), frame = Time.frameCount,
                scene = SceneManager.GetActiveScene().name, listening = manager != null && manager.IsListening,
                hubLoaded = PortalSessionFlow.Instance != null && PortalSessionFlow.Instance.HubLoaded, localPlayer = local != null,
                player = local != null ? local.name : null, model = local != null ? local.GetComponentInChildren<Animator>()?.name : null,
                prefab = manager != null && manager.NetworkConfig.PlayerPrefab != null ? manager.NetworkConfig.PlayerPrefab.name : null,
                equipmentReady = equipment != null && equipment.Ready, hasClass = equipment != null && equipment.HasClass,
                panelEnabled = livePanel != null && livePanel.isActiveAndEnabled, panelOpen = livePanel != null && livePanel.IsOpen,
                inputBlocked = GameplayInputGate.IsBlocked, openWindows = WindowRouter.HasOpenWindows
            };
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "progress.json"), JsonUtility.ToJson(progress, true));
        }
        private static void Tick()
        {
            WriteProgress();
            ReadRequest();
            if (testsPending && !EditorApplication.isCompiling && !EditorApplication.isUpdating && EditorApplication.timeSinceStartup >= testStartAt)
            {
                testsPending = false;
                testApi = ScriptableObject.CreateInstance<TestRunnerApi>();
                testApi.RegisterCallbacks(new Results());
                var filter = new Filter { testMode = TestMode.EditMode,
                    groupNames = new[] { "^DarkFantasy.EditorTests.(SkullCamera|CameraWall|CharacterBones|EquipmentWindow|EquipmentWorld|EquipmentItemPreview|EquipmentCamera|EquipmentFuture|EquipmentHud|HandItemLoadout|EntryClassPayload|UiWindowStack|WindowRouter|EquipmentMechanics|NetworkEquipment)" } };
                ownTestsRunning = true;
                testApi.Execute(new ExecutionSettings(filter));
            }
            if (hubStartAt > 0 && EditorApplication.timeSinceStartup >= hubStartAt && !EditorApplication.isPlayingOrWillChangePlaymode)
            { hubStartAt = 0; Begin(); }
            if (gameplayCaptureAt > 0 && EditorApplication.timeSinceStartup >= gameplayCaptureAt)
            {
                gameplayCaptureAt = 0;
                var eye = CurrentActor.GetComponentInChildren<Camera>();
                var mover = CurrentActor.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>();
                var model = CurrentActor.GetComponent<DarkFantasy.Locomotion.WatcherUhpaLocomotion>();
                var metrics = mover.Metrics;
                var skull = model.Model.GetComponent<DarkFantasy.Locomotion.WatcherFloatingSkull>().SkullRenderer;
                var cameraState = new System.Text.StringBuilder();
                cameraState.AppendLine("eye=" + CurrentActor.transform.InverseTransformPoint(eye.transform.position) + " rotation=" + eye.transform.eulerAngles + " near=" + eye.nearClipPlane + " fov=" + eye.fieldOfView);
                cameraState.AppendLine("height=" + metrics.Height + " headSize=" + metrics.HeadSize + " valid=" + metrics.IsValid + " skull=" + skull.bounds);
                var config = new SerializedObject(eye.GetComponent<DarkFantasy.Locomotion.ZombieHeadCamera>());
                foreach (string field in new[] { "eyeHeightFactor", "eyeForwardFactor", "hideHead", "eyeOffset", "rigAnimator" }) cameraState.AppendLine(field + "=" + config.FindProperty(field)?.propertyType + "/" + (field == "eyeOffset" ? config.FindProperty(field).vector3Value.ToString() : field == "hideHead" ? config.FindProperty(field).boolValue.ToString() : field == "rigAnimator" ? config.FindProperty(field).objectReferenceValue?.name : config.FindProperty(field).floatValue.ToString()));
                File.WriteAllText(Path.Combine(Output, gameplayCaptureName + "-camera.txt"), cameraState.ToString());
                ScreenCapture.CaptureScreenshot(Path.Combine(Output, gameplayCaptureName + ".png"));
            }
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) { deadline = 0; return; }
            if (deadline == 0) { deadline = EditorApplication.timeSinceStartup + 120; next = EditorApplication.timeSinceStartup + 2; }
            if (EditorApplication.timeSinceStartup > deadline) { Fail("Timed out waiting for the real hub/player/HUD."); return; }
            if (EditorApplication.timeSinceStartup < next) return;
            try
            {
                int stage = SessionState.GetInt(StageKey, 0);
                if (stage >= 3 && (panel == null || !panel.IsOpen || world == null || !world.IsOpen || world.SourceCamera == null || world.Texture == null))
                {
                    SessionState.SetInt(StageKey, 1); next = EditorApplication.timeSinceStartup + 1;
                    return;
                }
                var manager = NetworkManager.Singleton;
                if (stage == 0)
                {
                    if (SessionState.GetBool(FarmKey, false))
                    {
                        if (!StartFarmHost()) { Fail("Could not start farm preview host."); return; }
                        SessionState.SetInt(StageKey, 1); next = EditorApplication.timeSinceStartup + 2; return;
                    }
                    if (manager == null || PortalSessionFlow.Instance == null) return;
                    manager.NetworkConfig.ConnectionData = EntryClassPayload.Encode(2);
                    manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 17995, "127.0.0.1");
                    if (!manager.StartHost()) { Fail("The existing NetworkManager could not start a local host."); return; }
                    SessionState.SetInt(StageKey, 1); next = EditorApplication.timeSinceStartup + 2;
                    return;
                }
                if (stage == 1)
                {
                    string destination = SessionState.GetBool(FarmKey, false) ? "FranksFarm" : PortalSessionFlow.HubScene;
                    if (SceneManager.GetActiveScene().name != destination || CurrentActor == null) return;
                    var equipment = CurrentActor.GetComponent<NetworkEquipment>();
                    if (equipment == null || !equipment.Ready || !equipment.HasClass) return;
                    if (equipment.Snapshot.Owned != 0) { Fail("Expected a bare actor without automatically granted equipment."); return; }
                    var menu = UnityEngine.Object.FindAnyObjectByType<AdaptiveMainMenu>();
                    if (menu != null) menu.SetSessionMenu(false);
                    panel = CurrentActor.GetComponent<PlayerEquipmentPanel>();
                    if (panel == null || !panel.OpenWindow()) return;
                    var equipmentView = panel.GetComponentInChildren<EquipmentWindowView>();
                    equipmentView.Back();
                    equipmentView.SelectCell(EquipmentHudCell.HandPrimary);
                    world = panel.GetComponent<EquipmentWorldView>();
                    SessionState.SetInt(StageKey, 2); next = EditorApplication.timeSinceStartup + 1;
                    return;
                }
                if (stage == 2)
                {
                    if (panel == null || !panel.IsOpen) { SessionState.SetInt(StageKey, 1); return; }
                    if (world == null || !world.IsOpen || world.Texture == null) return;
                    var cells = panel.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Cell ")).ToArray();
                    if (cells.Length != EquipmentHudLayout.CellCount) { Fail("Expected exactly seven visible loadout cells."); return; }
                    if (CurrentActor.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 0) { Fail("The current player has no actual skinned model."); return; }
                    captureStartedAt = DateTime.UtcNow;
                    WriteActorRenderState();
                    ScreenCapture.CaptureScreenshot(Path.Combine(Output, "equipment-live-game.png"));
                    SessionState.SetInt(StageKey, 3); next = EditorApplication.timeSinceStartup + 2;
                    return;
                }
                if (stage == 3)
                {
                    string screenshot = Path.Combine(Output, "equipment-live-game.png");
                    if (!File.Exists(screenshot) || new FileInfo(screenshot).Length < 1000 || File.GetLastWriteTimeUtc(screenshot) < captureStartedAt) return;
                    var diagnostics = new Diagnostics
                    {
                        scene = SceneManager.GetActiveScene().name, player = CurrentActor.name,
                        cells = panel.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Cell ")).Select(button => button.name).ToArray(),
                        actualModel = CurrentActor.GetComponentInChildren<Animator>().name,
                        sourceEyeEnabled = world.SourceCamera.enabled, sourceEyeMask = world.SourceCamera.cullingMask,
                        renderWidth = world.Texture.width, renderHeight = world.Texture.height,
                        ownedItems = CurrentActor.GetComponent<NetworkEquipment>().Snapshot.Owned.ToString(),
                        screenshotPath = screenshot
                    };
                    File.WriteAllText(Path.Combine(Output, "equipment-live-state.json"), JsonUtility.ToJson(diagnostics, true));
                    File.Copy(screenshot, Path.Combine(Output, "equipment-paperdoll.png"), true);
                    panel.GetComponentInChildren<EquipmentWindowView>().OpenInventory(EquipmentHudCell.Head);
                    SessionState.SetInt(StageKey, 4); next = EditorApplication.timeSinceStartup + 1;
                    return;
                }
                if (stage == 4)
                {
                    captureStartedAt = DateTime.UtcNow;
                    ScreenCapture.CaptureScreenshot(Path.Combine(Output, "equipment-slot-inventory.png"));
                    SessionState.SetInt(StageKey, 5); next = EditorApplication.timeSinceStartup + 2;
                    return;
                }
                if (stage == 5)
                {
                    string inventoryCapture = Path.Combine(Output, "equipment-slot-inventory.png");
                    if (!File.Exists(inventoryCapture) || File.GetLastWriteTimeUtc(inventoryCapture) < captureStartedAt) return;
                    var view = panel.GetComponentInChildren<EquipmentWindowView>();
                    if (!view.InventoryOpen || view.InspectedCell != EquipmentHudCell.HandPrimary)
                    { Fail("Opening empty head inventory must retain the inspected real hand item."); return; }
                    SessionState.SetBool(PendingKey, false);
                    Debug.Log("[EquipmentLiveValidation] Real paperdoll and filtered head inventory captured; inspected hand card retained.");
                }
            }
            catch (Exception error) { Fail(error.ToString()); }
        }
        private static void PrepareFarmRendering()
        {
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (pipeline == null) throw new InvalidOperationException("Farm needs its existing URP pipeline.");
            var settings = new SerializedObject(pipeline);
            var list = settings.FindProperty("m_RendererDataList");
            int Register(string path)
            {
                var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>(path);
                if (data == null) throw new InvalidOperationException("Missing farm renderer: " + path);
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == data) return i;
                int slot = -1;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == null) { slot = i; break; }
                if (slot < 0) slot = list.arraySize++;
                list.GetArrayElementAtIndex(slot).objectReferenceValue = data;
                return slot;
            }
            int original = Register("Assets/Game/Rendering/Readable/Readable_Renderer.asset");
            int farm = Register("Assets/Game/Art/FranksFarmAtmosphere/FarmReadableRenderer.asset");
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline); AssetDatabase.SaveAssetIfDirty(pipeline);
            foreach (var preview in UnityEngine.Object.FindObjectsByType<DarkFantasy.Rendering.ReadableRendererPreview>(FindObjectsInactive.Include))
            {
                var config = new SerializedObject(preview);
                config.FindProperty("pipeline").objectReferenceValue = pipeline;
                config.FindProperty("readableIndex").intValue = farm;
                config.FindProperty("originalIndex").intValue = original;
                config.ApplyModifiedPropertiesWithoutUndo();
                preview.GetComponent<Camera>().GetUniversalAdditionalCameraData().SetRenderer(farm);
            }
        }        private static void WriteActorRenderState()
        {
            var info = new System.Text.StringBuilder();
            info.AppendLine("Actor " + CurrentActor.transform.position + " scale " + CurrentActor.transform.lossyScale);
            info.AppendLine("Capture " + world.CaptureCamera.transform.position + " forward " + world.CaptureCamera.transform.forward + " mask " + world.CaptureCamera.cullingMask + " fov " + world.CaptureCamera.fieldOfView);
            foreach (var renderer in CurrentActor.GetComponentsInChildren<Renderer>(true))
            {
                info.AppendLine(AnimationUtility.CalculateTransformPath(renderer.transform, CurrentActor.transform)
                    + " enabled=" + renderer.enabled + " active=" + renderer.gameObject.activeInHierarchy + " forcedOff=" + renderer.forceRenderingOff
                    + " scale=" + renderer.transform.lossyScale + " shadows=" + renderer.shadowCastingMode + " layer=" + renderer.gameObject.layer + " bounds=" + renderer.bounds
                    + " viewport=" + world.CaptureCamera.WorldToViewportPoint(renderer.bounds.center));
                foreach (var material in renderer.sharedMaterials) info.AppendLine("  Material " + material?.name + " / " + material?.shader?.name);
            }
            File.WriteAllText(Path.Combine(Output, "actor-render-state.txt"), info.ToString());
        }        private static bool StartFarmHost()
        {
            if (NetworkManager.Singleton != null) throw new InvalidOperationException("Farm preview expects no other session.");
            var skeleton = UnityEngine.Object.FindObjectsByType<DarkFantasy.Locomotion.WatcherUhpaLocomotion>(FindObjectsInactive.Exclude)
                .SingleOrDefault(actor => actor.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>() != null);
            if (skeleton == null || skeleton.Model == null || skeleton.Anatomy == null)
                throw new InvalidOperationException("Expected the farm's authored skeleton and anatomy; no fallback player is allowed.");
            farmActor = skeleton.gameObject;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab");
            var catalog = prefab.GetComponent<NetworkEquipment>().Catalog;
            if (!catalog.EnsureReady() || catalog.Class(2) == null) return false;
            var root = new GameObject("Farm equipment review host");
            var manager = root.AddComponent<NetworkManager>();
            var transport = root.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0, "127.0.0.1");
            manager.NetworkConfig = new NetworkConfig { EnableSceneManagement = false, NetworkTransport = transport };
            if (!manager.StartHost()) return false;
            EquipmentSessionStore.For(manager).Save(manager.LocalClientId, new EquipmentSnapshot
            { Version = EquipmentSnapshot.CurrentVersion, CatalogHash = catalog.Fingerprint, ClassId = 2 });
            var controller = farmActor.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            farmActor.transform.SetPositionAndRotation(new Vector3(0, .1f, 42), Quaternion.identity);
            if (controller != null) controller.enabled = true;
            farmActor.SetActive(false);
            var networkObject = farmActor.AddComponent<NetworkObject>();
            var equipment = farmActor.AddComponent<NetworkEquipment>();
            var settings = new SerializedObject(equipment);
            settings.FindProperty("catalog").objectReferenceValue = catalog;
            settings.ApplyModifiedPropertiesWithoutUndo();
            farmActor.AddComponent<PlayerEquipmentPanel>();
            farmActor.SetActive(true);
            networkObject.SpawnAsPlayerObject(manager.LocalClientId);
            Debug.Log("[EquipmentLiveValidation] HUD bound to existing farm actor: " + farmActor.name + "/" + skeleton.Model.name);
            return true;
        }        private static void Fail(string reason)
        {
            SessionState.SetBool(PendingKey, false);
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "failure.txt"), reason);
            Debug.LogError("[EquipmentLiveValidation] " + reason);
        }
        [Serializable] private sealed class Diagnostics
        {
            public string scene, player, actualModel, ownedItems, screenshotPath;
            public string[] cells;
            public bool sourceEyeEnabled;
            public int sourceEyeMask, renderWidth, renderHeight;
        }
    }
}
