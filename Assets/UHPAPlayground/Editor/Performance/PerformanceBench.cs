using System;
using System.IO;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Locomotion;
using UHPA.Playground.Performance;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UHPA.Playground.Editor
{
    [InitializeOnLoad]
    public static class PerformanceBench
    {
        public const string ScenePath = "Assets/UHPAPlayground/Scenes/PerformanceBench.unity";
        private const string ActiveKey = "UHPA.Perf.Active", StageKey = "UHPA.Perf.Stage", OutputKey = "UHPA.Perf.Output";
        private static double deadline;
        private static PerformanceBenchCapture capture;
        static PerformanceBench()
        {
            EditorApplication.playModeStateChanged += StateChanged;
            EditorApplication.update += Poll;
            deadline = EditorApplication.timeSinceStartup + 900;
        }
        [MenuItem("UHPA/Playground/Open Performance Bench")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else
            {
                var scene = BuildScene(false, 54);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Cannot save performance scene.");
            }
            FindDirector().SelectPipeline(CommandLinePipeline());
            Debug.Log("[UHPA] Performance Bench: 54 runtime bodies, 27 flat / 27 slope; selected " + FindDirector().Pipeline);
        }
        private static PerformancePipeline CommandLinePipeline()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-uhpaPipeline")
                {
                    if (i + 1 >= args.Length || !Enum.TryParse(args[i + 1], true, out PerformancePipeline value))
                        throw new ArgumentException("-uhpaPipeline expects New or Legacy.");
                    return value;
                }
            return PerformancePipeline.New;
        }
        public static Scene BuildScene(bool additive = true, int count = 54)
        {
            var matrix = AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(LabFixtureBuilder.MatrixPath);
            if (matrix == null || matrix.Fixtures.Count != 3) throw new InvalidOperationException("Build the three lab fixtures first.");
            float spacing = 8;
            foreach (var f in matrix.Fixtures)
            {
                if (f.Prefab == null || !RigBinder.TryBind(f.Prefab.transform.Find("Visual"), f.Profile, out var rig, out _))
                    throw new InvalidOperationException("Invalid bench fixture: " + f.Name);
                spacing = Mathf.Max(spacing, 14 * HumanoidMeasurements.Capture(rig).MinimumLegReach + 2 * rig.Height);
            }
            var previous = SceneManager.GetActiveScene();
            var scene = Application.isPlaying ? SceneManager.CreateScene("Temporary Performance Bench")
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            try
            {
                var root = new GameObject("UHPA Performance Bench");
                root.AddComponent<PerformanceBenchDirector>().Configure(matrix,
                    AssetDatabase.LoadAssetAtPath<UHPAGaitProfile>("Assets/UHPAPlayground/Data/Profiles/HealthyGait-phase-A.asset"),
                    AssetDatabase.LoadAssetAtPath<HumanoidGaitProfile>("Assets/UHPAPlayground/Data/Profiles/HealthyGait-candidate.asset"),
                    PerformancePipeline.New, count, spacing);
                for (int i = 0; i < 2; i++)
                {
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floor.name = i == 0 ? "Flat floor" : "+5 degree slope";
                    floor.transform.SetParent(root.transform);
                    var rotation = Quaternion.Euler(i * 5, 0, 0);
                    floor.transform.SetPositionAndRotation(new Vector3(i * spacing * 11, 0, 0) + rotation * Vector3.down * .25f, rotation);
                    // The gap between areas keeps every probe on its own surface.
                    floor.transform.localScale = new Vector3(spacing * 9.5f, .5f, spacing * 3.5f);
                    var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/UHPAPlayground/Data/HealthyLabFloor.mat");
                    if (material != null) floor.GetComponent<Renderer>().sharedMaterial = material;
                }
                var light = new GameObject("Bench light").AddComponent<Light>();
                light.transform.SetParent(root.transform); light.type = LightType.Directional; light.intensity = 1.5f;
                light.transform.rotation = Quaternion.Euler(48, -30, 0);
                var camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.transform.SetParent(root.transform); camera.tag = "MainCamera";
                camera.transform.position = new Vector3(spacing * 5.5f, spacing * 11, -spacing * 5);
                camera.transform.LookAt(new Vector3(spacing * 5.5f, 0, 0));
                camera.farClipPlane = spacing * 30;
                return scene;
            }
            catch
            {
                if (Application.isPlaying) SceneManager.UnloadSceneAsync(scene); else EditorSceneManager.CloseScene(scene, true);
                throw;
            }
            finally { if (additive && previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        }
        public static void RunFromCommandLine()
        {
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use -batchmode without -quit or -nographics.");
                foreach (string arg in Environment.GetCommandLineArgs())
                    if (arg == "-nographics" || arg == "-quit") throw new ArgumentException("Remove -nographics and -quit.");
                Open();
                string output = Path.GetFullPath("output/uhpa/perf/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                Directory.CreateDirectory(output);
                SessionState.SetString(OutputKey, output); SessionState.SetInt(StageKey, 0); SessionState.SetBool(ActiveKey, true);
                BeginSession(0);
            }
            catch (Exception e) { Fail(e); }
        }
        private static PerformanceBenchDirector FindDirector() => UnityEngine.Object.FindAnyObjectByType<PerformanceBenchDirector>();
        private static string SessionId(int stage) => stage == 0 ? "New-comparison" : stage == 1 ? "Legacy-comparison" : "New-target";
        private static void BeginSession(int stage)
        {
            FindDirector().SelectPipeline(stage == 1 ? PerformancePipeline.Legacy : PerformancePipeline.New);
            FindDirector().SelectSpeedMode(stage == 2 ? PerformanceSpeedMode.Target : PerformanceSpeedMode.Comparison);
            deadline = EditorApplication.timeSinceStartup + 900;
            EditorApplication.EnterPlaymode();
        }
        private static void StateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            try
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    capture = FindDirector().gameObject.AddComponent<PerformanceBenchCapture>();
                    capture.Begin(SessionState.GetString(OutputKey, ""));
                    deadline = EditorApplication.timeSinceStartup + 900;
                }
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    capture = null;
                    string output = SessionState.GetString(OutputKey, "");
                    int stage = SessionState.GetInt(StageKey, 0);
                    if (!File.Exists(Path.Combine(output, SessionId(stage) + ".json")))
                        throw new IOException("Play session ended without measurement results.");
                    if (stage < 2)
                    {
                        SessionState.SetInt(StageKey, stage + 1);
                        EditorApplication.delayCall += () => BeginSession(stage + 1);
                    }
                    else
                    {
                        PerformanceBenchReport.WriteComparison(output);
                        SessionState.SetBool(ActiveKey, false);
                        FindDirector().SelectPipeline(PerformancePipeline.New);
                        FindDirector().SelectSpeedMode(PerformanceSpeedMode.Comparison);
                        Debug.Log("[UHPA] Performance reports saved: " + output);
                        EditorApplication.Exit(0);
                    }
                }
            }
            catch (Exception e) { Fail(e); }
        }
        private static void Poll()
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (EditorApplication.timeSinceStartup > deadline) { Fail(new TimeoutException("Performance bench exceeded 900 seconds per session.")); return; }
            if (capture == null) return;
            if (!string.IsNullOrEmpty(capture.Failure)) { Fail(new InvalidOperationException(capture.Failure)); return; }
            if (capture.Completed) { capture = null; EditorApplication.ExitPlaymode(); }
        }
        private static void Fail(Exception exception)
        {
            SessionState.SetBool(ActiveKey, false);
            Debug.LogException(exception);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
