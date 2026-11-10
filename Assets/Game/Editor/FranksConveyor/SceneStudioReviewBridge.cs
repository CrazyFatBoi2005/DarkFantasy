using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    // Explicit requests only: never rebuilds, saves, or changes scene on import.
    [InitializeOnLoad]
    public static class SceneStudioReviewBridge
    {
        const string Output = "output/scene-studio-review";
        static double next;
        static TestRunnerApi runner;
        static SceneStudioReviewBridge() { EditorApplication.update += Poll; TestRunnerApi.RegisterTestCallback(new Results()); }
        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + .5;
            if (File.Exists(Output + "/capture.request"))
            {
                File.Delete(Output + "/capture.request");
                if (EditorApplication.isPlaying) ScreenCapture.CaptureScreenshot(Output + "/game.png");
            }
            var request = Output + "/status.request";
            if (File.Exists(request))
            {
                File.Delete(request);
                var scene = SceneManager.GetActiveScene();
                File.WriteAllText(Output + "/status.txt", $"project={Application.dataPath}\nscene={scene.path}\ndirty={scene.isDirty}\nplaying={EditorApplication.isPlaying}\nroots={scene.rootCount}\n");
            }
            request = Output + "/tests.request";
            var menuRequest = Output + "/forest.request";
            if (File.Exists(menuRequest) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                string action = File.ReadAllText(menuRequest).Trim();
                File.Delete(menuRequest);
                try
                {
                    if (action == "validate") File.WriteAllText(Output + "/forest-validation.txt", ForestApproachPass.Validate());
                    else if (action == "apply") ForestApproachPass.Apply();
                    else throw new InvalidOperationException("Unknown forest action");
                    File.WriteAllText(Output + "/forest-result.txt", action + " completed");
                }
                catch (Exception e) { File.WriteAllText(Output + "/forest-result.txt", e.ToString()); Debug.LogException(e); }
            }
            if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || runner != null) return;
            var names = File.ReadAllLines(request);
            File.Delete(request);
            runner = ScriptableObject.CreateInstance<TestRunnerApi>();
            SessionState.SetBool("SceneStudioReviewTests", true);
            runner.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, testNames = names }));
        }
        sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                if (!SessionState.GetBool("SceneStudioReviewTests", false)) return;
                SessionState.SetBool("SceneStudioReviewTests", false);
                Directory.CreateDirectory(Output);
                TestRunnerApi.SaveResultToFile(result, Output + "/editmode-results.xml");
                File.WriteAllText(Output + "/tests.txt", $"{result.ResultState} passed={result.PassCount} failed={result.FailCount}\n");
                UnityEngine.Object.DestroyImmediate(runner);
                runner = null;
            }
        }
    }
}
