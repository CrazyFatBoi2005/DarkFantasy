using System.IO;
using System.Linq;
using DarkFantasy.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class PlayerMapRevealTuning
    {
        private const string Request = "Temp/map-reveal-tuning.request";
        private const string Output = "output/player-map/smooth-reveal";
        private static double nextPoll;
        static PlayerMapRevealTuning() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            File.Delete(Request);
            ApplyAndVerify();
        }
        [MenuItem("Dark Fantasy/Map/Open Circular Lab")]
        public static void OpenCircularLab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.OpenScene(PlayerMapSetup.ScenePath, OpenSceneMode.Single);
            var session = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MapSession>(true)).Single();
            var serialized = new SerializedObject(session);
            // A separate lab campaign preserves earlier playtest saves without displaying their cell-shaped history.
            serialized.FindProperty("campaignId").stringValue = "map-lab-circular-v2";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[DarkFantasy] Circular lab prepared: 1 session, radius {MapSession.DefaultRevealRadius}m, separate test campaign.");
            PlayerMapSetup.OpenAndPlay();
        }
        [MenuItem("Dark Fantasy/Map/Apply Default Circular Reveal")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetSceneByPath(PlayerMapSetup.ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(PlayerMapSetup.ScenePath, OpenSceneMode.Additive);
            var session = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MapSession>(true)).Single();
            var serialized = new SerializedObject(session);
            serialized.FindProperty("revealRadius").floatValue = MapSession.DefaultRevealRadius;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(session);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory(Output);
            RenderComparison(session.Definition);
            if (opened) EditorSceneManager.CloseScene(scene, true);
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Results(api));
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode,
                testNames = new[] { "DarkFantasy.EditorTests.PlayerMapTests" } }));
        }
        private static void RenderComparison(MapDefinition definition)
        {
            var exploration = new MapExploration(definition);
            exploration.Reveal(0, definition.WorldBounds.center, MapSession.DefaultRevealRadius);
            var mask = new Texture2D(definition.Width, definition.Height, TextureFormat.RGBA32, false);
            mask.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[definition.Width * definition.Height];
            for (int y = 0; y < definition.Height; y++) for (int x = 0; x < definition.Width; x++)
                pixels[y * definition.Width + x] = exploration.IsRevealed(0,x,y) ? Color.white : Color.black;
            mask.SetPixels(pixels); mask.Apply();
            var circular = new MapFogRaster(definition.WorldBounds);
            circular.Apply(exploration, 0);
            var circleTexture = new Texture2D(circular.Width,circular.Height,TextureFormat.RGBA32,false);
            var circlePixels = (Color32[])circular.Pixels.Clone();
            for (int i = 0; i < circlePixels.Length; i++)
            { byte known = (byte)(255-circlePixels[i].a); circlePixels[i] = new Color32(known,known,known,255); }
            circleTexture.SetPixels32(circlePixels); circleTexture.Apply();
            File.WriteAllBytes(Output + "/Circular.png",circleTexture.EncodeToPNG());
            Object.DestroyImmediate(circleTexture);
            var rt = RenderTexture.GetTemporary(512,512,0,RenderTextureFormat.ARGB32);
            var capture = new Texture2D(512,512,TextureFormat.RGB24,false);
            var previous = RenderTexture.active;
            try
            {
                foreach (var mode in new[] { FilterMode.Point, FilterMode.Bilinear })
                {
                    mask.filterMode = mode;
                    Graphics.Blit(mask,rt); RenderTexture.active = rt;
                    capture.ReadPixels(new Rect(0,0,512,512),0,0); capture.Apply();
                    File.WriteAllBytes(Output + "/" + mode + ".png", capture.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(mask); Object.DestroyImmediate(capture);
            }
        }
        private sealed class Results : ICallbacks
        {
            private readonly TestRunnerApi api;
            public Results(TestRunnerApi api) { this.api = api; }
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor test) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                string summary = $"PASS={result.PassCount} FAIL={result.FailCount} SKIP={result.SkipCount}; radius={MapSession.DefaultRevealRadius}m; circular=true";
                File.WriteAllText(Output + "/verification.txt", summary);
                Debug.Log("[MapRevealTuning] " + summary);
                double readyAt = EditorApplication.timeSinceStartup + 5;
                void FinishWhenIdle()
                {
                    if (EditorApplication.timeSinceStartup < readyAt || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                    EditorApplication.update -= FinishWhenIdle;
                    api.UnregisterCallbacks(this);
                    Object.DestroyImmediate(api);
                    if (result.FailCount != 0 || result.PassCount == 0) return;
                    if (File.Exists("Temp/map-circle-build.request"))
                    {
                        File.Delete("Temp/map-circle-build.request");
                        PlayerMapBuild.BuildProbe();
                    }
                    PlayerMapSetup.OpenAndPlay();
                }
                EditorApplication.update += FinishWhenIdle;
            }
        }
    }
}
