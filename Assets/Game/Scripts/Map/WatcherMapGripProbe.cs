#if UNITY_EDITOR
using System;
using System.IO;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad, DefaultExecutionOrder(32000)]
    public sealed class WatcherMapGripProbe : MonoBehaviour
    {
        const string Armed = "DF.WatcherMapGripProbe";
        static bool FirstPerson => SessionState.GetBool(Armed + ".FirstPerson", false);
        static string Folder => FirstPerson ? "/tmp/df-watcher-map-fp" :
            SessionState.GetBool(Armed + ".Farm", false) ? "/tmp/df-watcher-map-franks" : "/tmp/df-watcher-map-runtime";
        const int Hz = 24, End = 120;
        Camera observer;
        PlayerMapView view;
        WatcherMapPose pose;
        RenderTexture surface;
        Texture2D image;
        int tick, wait;
        bool sawRead, sawClose;

        static WatcherMapGripProbe()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode) return;
                if (SessionState.GetBool(Armed, false))
                    new GameObject(nameof(WatcherMapGripProbe)).AddComponent<WatcherMapGripProbe>();
                if (SessionState.GetBool(Armed + ".Workshop", false))
                    EditorApplication.update += CheckWorkshop;
            };
        }

        static GripWorkshop workshop;
        static double workshopStarted;
        public static void RunWorkshop()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/GripWorkshop.unity");
            SessionState.SetBool(Armed + ".Workshop", true);
            EditorApplication.EnterPlaymode();
        }

        static void CheckWorkshop()
        {
            if (!EditorApplication.isPlaying) return;
            if (!workshop)
            {
                workshop = Object.FindAnyObjectByType<GripWorkshop>();
                if (workshopStarted == 0) workshopStarted = EditorApplication.timeSinceStartup;
            }
            if (workshop && workshop.Draft && !workshop.MapMode) workshop.SetMapMode(true);
            if (!workshop || !workshop.MapPose || !workshop.MapPose.MapReady)
            {
                if (EditorApplication.timeSinceStartup - workshopStarted < 10) return;
                EndWorkshop(false);
                return;
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab");
            bool valid = workshop.MapMode && workshop.MapPose.Grip == source.GetComponent<WatcherMapPose>().Grip &&
                workshop.MapPose.GripError.x < .015f && workshop.MapPose.GripError.y < .015f;
            workshop.SetMapMode(false);
            EndWorkshop(valid && workshop.CurrentItem && workshop.CurrentItem.IsHeld && !workshop.MapPose.Playing);
        }

        static void EndWorkshop(bool passed)
        {
            EditorApplication.update -= CheckWorkshop;
            SessionState.EraseBool(Armed + ".Workshop");
            Debug.Log(passed ? "WATCHER_GRIP_WORKSHOP_PASS: shared asset, both contacts, return to item mode." : "WATCHER_GRIP_WORKSHOP_FAIL");
            EditorApplication.delayCall += () => EditorApplication.Exit(passed ? 0 : 1);
        }

        public static void RunFarm() => OpenFarm(false);
        public static void RunFarmFirstPerson() => OpenFarm(true);

        static void OpenFarm(bool firstPerson)
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            var player = GameObject.Find("Player");
            if (!player || !player.GetComponent<WatcherMapPose>() || !Object.FindAnyObjectByType<MapSession>())
                throw new InvalidOperationException("FranksConveyor is missing the configured player and map.");
            Arm(true, firstPerson);
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/GripWorkshop.unity");
            var lab = Object.FindAnyObjectByType<GripWorkshop>();
            var data = new SerializedObject(lab);
            var preview = (Component)data.FindProperty("player").objectReferenceValue;
            preview.gameObject.SetActive(false);
            foreach (var candidate in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) candidate.enabled = false;
            lab.enabled = false;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.name = "Gameplay Watcher · Map Probe";
            player.transform.SetPositionAndRotation(new Vector3(0, .04f, 0), Quaternion.identity);
            var handData = new SerializedObject(player.GetComponent<ItemHands>());
            handData.FindProperty("startingItem").objectReferenceValue = null;
            handData.ApplyModifiedPropertiesWithoutUndo();
            var map = new GameObject("Grip Workshop · Map session").AddComponent<MapSession>();
            var mapData = new SerializedObject(map);
            mapData.FindProperty("offlinePlayer").objectReferenceValue = player.transform;
            mapData.FindProperty("campaignId").stringValue = "watcher-action-grip-proof";
            mapData.FindProperty("definition").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/Game/MapLab/LabMap.asset");
            mapData.ApplyModifiedPropertiesWithoutUndo();
            Arm(false);
        }

        static void Arm(bool farm, bool firstPerson = false)
        {
            SessionState.SetBool(Armed + ".Farm", farm);
            SessionState.SetBool(Armed + ".FirstPerson", firstPerson);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder + "/pose.csv", "frame,key,open,visible,playing,left_m,right_m\n");
            SessionState.SetBool(Armed, true);
            EditorApplication.EnterPlaymode();
        }

        void Start()
        {
            try
            {
                Time.captureFramerate = Hz;
                bool farm = SessionState.GetBool(Armed + ".Farm", false);
                pose = GameObject.Find(farm ? "Player" : "Gameplay Watcher · Map Probe").GetComponent<WatcherMapPose>();
                if (farm)
                {
                    var controller = pose.GetComponent<CharacterController>();
                    controller.enabled = false;
                    pose.transform.SetPositionAndRotation(new Vector3(0, 6.12f, 8), Quaternion.identity);
                    controller.enabled = true;
                    var mover = pose.GetComponent<PlayerBodyMover>();
                    mover.Autopilot = true;
                    mover.ResetMotionAfterRecovery();
                    if (FirstPerson) mover.SetEventFocusLook(pose.transform.rotation * Quaternion.Euler(48f, 0, 0));
                }
                if (!pose || !pose.IsBound) throw new InvalidOperationException("Prefab map pose did not bind to the Watcher.");
                if (FirstPerson)
                    observer = pose.GetComponent<ItemHands>().OwnerViewCamera;
                else
                {
                    observer = new GameObject("Map proof camera").AddComponent<Camera>();
                    observer.enabled = false;
                    observer.fieldOfView = 37;
                    observer.clearFlags = CameraClearFlags.SolidColor;
                    observer.backgroundColor = new Color(.115f, .135f, .16f);
                    observer.GetUniversalAdditionalCameraData().SetRenderer(1);
                }
                surface = new RenderTexture(960, 540, 24);
                image = new Texture2D(960, 540, TextureFormat.RGB24, false);
                foreach (var skin in pose.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
            }
            catch (Exception error) { Finish(error); }
        }

        void LateUpdate()
        {
            if (!SessionState.GetBool(Armed, false) || !pose) return;
            try
            {
                if (!view)
                {
                    view = pose.GetComponent<PlayerMapView>();
                    if (view && SessionState.GetBool(Armed + ".Farm", false) && view.ToggleKey != UnityEngine.InputSystem.Key.P)
                        throw new InvalidOperationException("Farm map lost its distinct key binding.");
                    if (++wait > Hz * 8) throw new InvalidOperationException("No map session on gameplay prefab.");
                    return;
                }
                if (++wait < Hz) return;
                if (tick == 10) view.Open();
                if (tick == 70) view.Close();
                sawRead |= view.IsMapVisible && pose.MapReady;
                sawClose |= tick > 70 && !view.IsOpen && pose.Playing;
                if (tick >= End)
                {
                    if (!sawRead || !sawClose || pose.Playing || view.IsOpen)
                        throw new InvalidOperationException("Gameplay map did not complete draw, read and stow.");
                    Debug.Log("WATCHER_MAP_PLAY_PASS: gameplay prefab drew, opened and stowed.");
                    Finish(null);
                    return;
                }

                var root = pose.transform;
                Vector3 focus = root.TransformPoint(tick >= 50 && tick < 70 ? new Vector3(0, 1.18f, .23f) : new Vector3(0, 1.04f, .13f));
                Vector3 offset = new Vector3(-.62f, .53f, 2.34f);
                if (tick >= 50 && tick < 70) offset *= .60f;
                if (!FirstPerson)
                {
                    observer.transform.position = focus + root.rotation * offset;
                    observer.transform.LookAt(focus);
                }
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(observer, new UniversalRenderPipeline.SingleCameraRequest { destination = surface });
                var previous = RenderTexture.active;
                RenderTexture.active = surface;
                image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                image.Apply(false);
                RenderTexture.active = previous;
                File.WriteAllBytes($"{Folder}/{tick:D4}.jpg", image.EncodeToJPG(91));
                var miss = pose.GripError;
                File.AppendAllText(Folder + "/pose.csv", FormattableString.Invariant($"{tick},{pose.PoseKey},{view.IsOpen},{view.IsMapVisible},{pose.Playing},{miss.x:F4},{miss.y:F4}\n"));
                tick++;
            }
            catch (Exception error) { Finish(error); }
        }

        void Finish(Exception error)
        {
            SessionState.SetBool(Armed, false);
            if (error != null) Debug.LogException(error);
            EditorApplication.delayCall += () => EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
#endif
