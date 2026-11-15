using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class RavenFlightLabBuilder
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/RavenFlightLab.unity";
        public const string AssetRoot = "Assets/Game/Art/Models/NecromancerRaven";
        public const string PrefabPath = "Assets/Game/Prefabs/Raven_FlightLab.prefab";
        private const int Layer = 30;
        private const string TestsKey = "DarkFantasy.RavenFlight.TestsPending";
        private const string AutoPlayKey = "DarkFantasy.RavenFlight.AutoPlay";
        private const string PlayAfterKey = "DarkFantasy.RavenFlight.PlayAfter";
        private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "output/necromancer-raven/flight-lab");
        private static double next;
        private static string message = "Raven flight laboratory connected";
        private static bool recording, movie;
        private static int movieFrame;
        private const int MovieFps = 40;
        private const int MovieFrames = MovieFps * 20;
        private static readonly List<Sample> samples = new List<Sample>();
        private static readonly List<string> errors = new List<string>();
        private static TestRunnerApi testApi;
        private static readonly float[] SampleTimes = { .25f, 1.8f, 3.5f, 5.7f, 6.7f, 7.2f, 9.1f, 11.8f, 16.7f, 17.2f };
        [Serializable] private sealed class State { public string utc, message, project; public bool playing, compiling; public string[] scenes; public int movieFrames; }
        [Serializable] private sealed class Sample { public float elapsed, footY, rootY, poseTime; public string phase; public int leg; public Vector3 position; public bool finite, anchored; }
        [Serializable] private sealed class PlayReport { public bool passed; public string utc; public Sample[] samples; public string[] errors; }
        [Serializable] private sealed class BuildReport { public string scene, prefab; public int triangles, bones, clips, blendShapes; public float modelScale; public string[] clipNames; }

        static RavenFlightLabBuilder()
        {
            EditorApplication.update += Tick;
            Application.logMessageReceived += (text, trace, type) => { if (recording && (type == LogType.Error || type == LogType.Exception)) errors.Add(text); };
            if (SessionState.GetBool(TestsKey, false)) RegisterCallbacks();
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + (movie ? .02 : .25);
            Directory.CreateDirectory(Output);
            if (!EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                string request = Path.Combine(Output, "request.txt");
                if (File.Exists(request))
                {
                    string command = File.ReadAllText(request).Trim();
                    if (command == "play" && EditorApplication.timeSinceStartup < SessionState.GetFloat(PlayAfterKey, 0)) return;
                    File.Delete(request);
                    try
                    {
                        if (command == "probe") message = "Native Raven bridge ready";
                        else if (command == "refresh") AssetDatabase.Refresh();
                        else if (command == "build") BuildScene();
                        else if (command == "tests") RunTests(false);
                        else if (command == "all") { BuildScene(); RunTests(true); }
                        else if (command == "play") PlayReview();
                        else if (command == "movie") BeginMovie();
                        else if (command == "cycle") CaptureWingbeat();
                        else throw new InvalidOperationException("Unknown raven laboratory command");
                    }
                    catch (Exception ex) { message = ex.ToString(); Debug.LogException(ex); }
                }
                if (recording && EditorApplication.isPlaying && !EditorApplication.isPaused) RecordPlay();
                if (movie && !EditorApplication.isPlayingOrWillChangePlaymode) RecordMovieFrame();
            }
            File.WriteAllText(Path.Combine(Output, "state.json"), JsonUtility.ToJson(new State {
                utc = DateTime.UtcNow.ToString("o"), message = message, project = Path.GetDirectoryName(Application.dataPath),
                playing = EditorApplication.isPlaying, compiling = EditorApplication.isCompiling, movieFrames = movieFrame,
                scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).path + " dirty=" + SceneManager.GetSceneAt(i).isDirty).ToArray()
            }, true));
        }

        private static void Assign(UnityEngine.Object obj, string name, UnityEngine.Object value)
        {
            var so = new SerializedObject(obj); so.FindProperty(name).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static Material Matte(string name, Color color, Texture texture = null)
        {
            string path = AssetRoot + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetColor("_BaseColor", color); material.SetFloat("_Metallic", 0); material.SetFloat("_Smoothness", 0);
            material.SetFloat("_SpecularHighlights", 0); material.SetFloat("_EnvironmentReflections", 0);
            material.SetFloat("_Cull", 0); material.doubleSidedGI = true;
            if (texture) material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material); return material;
        }
        private static void LayerAll(GameObject root) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer; }
        private static GameObject Cylinder(string name, Vector3 a, Vector3 b, float radius, Material material, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); go.name = name; go.layer = Layer;
            go.transform.SetParent(parent, false); go.transform.position = (a + b) * .5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
            go.transform.localScale = new Vector3(radius * 2, Vector3.Distance(a, b) * .5f, radius * 2);
            go.GetComponent<Renderer>().sharedMaterial = material; return go;
        }
        private static Transform Tree(string name, float x, Material wood)
        {
            var root = new GameObject(name).transform;
            float outward = x < 0 ? -1 : 1, trunk = x + outward * .75f;
            Cylinder("Trunk", new Vector3(trunk, 0, 0), new Vector3(trunk, 1.9f, 0), .16f, wood, root);
            Cylinder("Main_Branch", new Vector3(trunk, 1.65f, 0), new Vector3(x, 2.11f, 0), .085f, wood, root);
            Cylinder("Perching_Branch", new Vector3(x, 2.11f, -.38f), new Vector3(x, 2.11f, .38f), .07f, wood, root);
            Cylinder("Outer_Fork", new Vector3(trunk, 1.4f, 0), new Vector3(trunk + outward * .5f, 2.45f, .12f), .065f, wood, root);
            var perch = new GameObject("Perch_" + name).transform; perch.SetParent(root, true); perch.position = new Vector3(x, 2.18f, 0);
            return perch;
        }
        private static int ReadableRenderer()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!pipeline) throw new InvalidOperationException("URP must be active for the Raven laboratory");
            var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue && list.GetArrayElementAtIndex(i).objectReferenceValue.name.Contains("Readable")) return i;
            throw new InvalidOperationException("Readable renderer is required; preserve the project rendering setup");
        }

        [MenuItem("Dark Fantasy/Necromancer/Raven/0 Build And Validate")]
        public static void BuildAndValidate() { BuildScene(); RunTests(true); }

        [MenuItem("Dark Fantasy/Necromancer/Raven/1 Build Flight Laboratory")]
        public static void BuildScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before building the Raven laboratory");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string modelPath = AssetRoot + "/Raven_FlightRig.glb";
            var importer = AssetImporter.GetAtPath(modelPath);
            if (!importer) throw new InvalidOperationException("Rigged Raven GLB must be imported first");
            var importerSettings = new SerializedObject(importer);
            var animationMethod = importerSettings.FindProperty("importSettings.animationMethod");
            if (animationMethod == null) throw new InvalidOperationException("glTF animation setting unavailable");
            if (animationMethod.intValue != 1) { animationMethod.intValue = 1; importerSettings.ApplyModifiedPropertiesWithoutUndo(); importer.SaveAndReimport(); }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var sourceClips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            if (!model || sourceClips.Length != 4) throw new InvalidOperationException("The Raven needs its skin and exactly four source clips");
            var clips = new Dictionary<string, AnimationClip>();
            foreach (string kind in new[] { "Perch", "Takeoff", "Flight", "Land" })
            {
                var source = sourceClips.Single(c => c.name.Contains(kind));
                string path = AssetRoot + "/Raven_" + kind + "_8fps.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip) EditorUtility.CopySerialized(source, clip); else { clip = UnityEngine.Object.Instantiate(source); clip.hideFlags = HideFlags.None; AssetDatabase.CreateAsset(clip, path); }
                clip.name = "Raven_" + kind + "_8fps"; clip.frameRate = RavenFlightLabPreview.PoseFps; clip.legacy = true; clip.wrapMode = WrapMode.ClampForever;
                EditorUtility.SetDirty(clip); clips[kind] = clip;
            }
            string texturePath = AssetRoot + "/Raven_Albedo.png";
            var ti = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (!ti) throw new InvalidOperationException("Raven albedo required");
            ti.filterMode = FilterMode.Point; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            var ravenMaterial = Matte("Raven_Matte", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            var wood = Matte("Lab_Wood", new Color(.20f, .165f, .13f));
            var floor = Matte("Lab_Ground", new Color(.17f, .18f, .19f));
            var prior = SceneManager.GetActiveScene();
            var old = SceneManager.GetSceneByPath(ScenePath);
            if (old.IsValid() && old.isDirty) throw new InvalidOperationException("The Raven scene has unsaved edits");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); SceneManager.SetActiveScene(scene);
            if (old.IsValid() && old.isLoaded) EditorSceneManager.CloseScene(old, true);
            var perchA = Tree("Tree_A", -3, wood); var perchB = Tree("Tree_B", 3, wood);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name = "Ground"; ground.layer = Layer;
            ground.transform.position = new Vector3(0, -.06f, 0); ground.transform.localScale = new Vector3(12, .12f, 7); ground.GetComponent<Renderer>().sharedMaterial = floor;
            var actor = new GameObject("Raven_Flight_Test");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, actor.transform); visual.name = "Raven_Visual";
            const float scale = .60f / .82987702f;
            visual.transform.localScale = Vector3.one * scale; visual.transform.localPosition = Vector3.up * (.409603f * scale);
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { skin.sharedMaterials = Enumerable.Repeat(ravenMaterial, skin.sharedMaterials.Length).ToArray(); skin.updateWhenOffscreen = true; skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 4); }
            var animation = visual.GetComponentInChildren<Animation>();
            if (!animation) throw new InvalidOperationException("Legacy glTF Animation component unavailable");
            animation.playAutomatically = false; animation.cullingType = AnimationCullingType.AlwaysAnimate; animation.Stop();
            var preview = actor.AddComponent<RavenFlightLabPreview>();
            Assign(preview, "modelAnimation", animation); Assign(preview, "perchClip", clips["Perch"]); Assign(preview, "takeoffClip", clips["Takeoff"]);
            Assign(preview, "flightClip", clips["Flight"]); Assign(preview, "landingClip", clips["Land"]);
            LayerAll(actor);
            Directory.CreateDirectory("Assets/Game/Prefabs"); PrefabUtility.SaveAsPrefabAssetAndConnect(actor, PrefabPath, InteractionMode.AutomatedAction);
            Assign(preview, "perchA", perchA); Assign(preview, "perchB", perchB); preview.ApplyTime(0);
            var camera = new GameObject("Raven_Lab_Camera").AddComponent<Camera>(); camera.tag = "MainCamera"; camera.depth = 101;
            camera.cullingMask = 1 << Layer; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.045f, .055f, .075f);
            camera.fieldOfView = 43; camera.nearClipPlane = .03f; camera.farClipPlane = 35; camera.allowMSAA = false;
            camera.transform.position = new Vector3(0, 4.5f, -10.8f); camera.transform.LookAt(new Vector3(0, 2.3f, 0));
            camera.GetUniversalAdditionalCameraData().SetRenderer(ReadableRenderer()); camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.gameObject.AddComponent<AudioListener>();
            var key = new GameObject("Cold_Key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.7f;
            key.color = new Color(.82f, .88f, 1); key.cullingMask = 1 << Layer; key.transform.rotation = Quaternion.Euler(42, -25, 0);
            foreach (var pos in new[] { new Vector3(-3, 3.2f, -2), new Vector3(3, 3.2f, -2), new Vector3(0, 4.5f, 1) })
            {
                var fill = new GameObject("Warm_Fill").AddComponent<Light>(); fill.type = LightType.Point; fill.range = 7; fill.intensity = 11;
                fill.color = new Color(.96f, .83f, .63f); fill.cullingMask = 1 << Layer; fill.transform.position = pos;
            }
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.16f, .18f, .22f); RenderSettings.fog = false;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)); if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save Raven scene");
            AssetDatabase.SaveAssets();
            var s = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            File.WriteAllText(Path.Combine(Output, "unity-build.json"), JsonUtility.ToJson(new BuildReport { scene = ScenePath, prefab = PrefabPath,
                bones = s.bones.Length, triangles = s.sharedMesh.triangles.Length / 3, clips = clips.Count, blendShapes = s.sharedMesh.blendShapeCount,
                clipNames = clips.Values.Select(c => c.name).ToArray(), modelScale = scale }, true));
            if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
            message = "Raven scene and prefab built through native Unity APIs";
            Debug.Log("[DarkFantasy] Raven flight laboratory: 2 trees, 1 skinned raven, 4 clips at 8 fps.");
        }

        [MenuItem("Dark Fantasy/Necromancer/Raven/2 Open And Play")]
        public static void PlayReview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Already in Play Mode");
            for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Unsaved scene edits must be preserved before opening Raven laboratory");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); EditorApplication.ExecuteMenuItem("Window/General/Game");
            samples.Clear(); errors.Clear(); recording = true; EditorApplication.isPlaying = true; message = "Recording native flight/landing verification";
        }
        private static Camera LabCamera() { return GameObject.Find("Raven_Lab_Camera").GetComponent<Camera>(); }
        private static void Capture(Camera camera, string name, int width = 960, int height = 540)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, antiAliasing = 1 }; target.Create();
            var old = RenderTexture.active; Texture2D image = null;
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Output, name + ".png"), image.EncodeToPNG());
            }
            finally { RenderTexture.active = old; if (image) UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target); }
        }
        private static float FeetY(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh(); skin.BakeMesh(mesh);
            try
            {
                var vertices = mesh.vertices; var weights = skin.sharedMesh.boneWeights; float minimum = float.PositiveInfinity;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var w = weights[i]; bool foot = (w.weight0 > .4f && skin.bones[w.boneIndex0].name.Contains("Foot_"))
                        || (w.weight1 > .4f && skin.bones[w.boneIndex1].name.Contains("Foot_"));
                    if (foot) minimum = Mathf.Min(minimum, (skin.transform.position + skin.transform.rotation * vertices[i]).y);
                }
                return minimum;
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }
        private static void RecordPlay()
        {
            var actor = UnityEngine.Object.FindAnyObjectByType<RavenFlightLabPreview>();
            if (!actor || samples.Count >= SampleTimes.Length || actor.Elapsed < SampleTimes[samples.Count]) return;
            float feet = FeetY(actor.GetComponentInChildren<SkinnedMeshRenderer>());
            bool perched = actor.Phase == RavenFlightLabPreview.FlightPhase.Perched || actor.Phase == RavenFlightLabPreview.FlightPhase.Resting;
            samples.Add(new Sample { elapsed = actor.Elapsed, position = actor.transform.position, rootY = actor.transform.position.y, footY = feet,
                phase = actor.Phase.ToString(), leg = actor.Leg, poseTime = actor.LastPoseTime, finite = !float.IsNaN(feet) && !float.IsInfinity(feet),
                anchored = !perched || Mathf.Abs(feet - actor.transform.position.y) < .035f });
            Capture(LabCamera(), "play-" + samples.Count);
            if (samples.Count == 4 || samples.Count == 6)
            {
                var cam = LabCamera(); var position = cam.transform.position; var rotation = cam.transform.rotation;
                try { var focus = actor.transform.position + Vector3.up * .28f; cam.transform.position = focus + actor.transform.forward * 1.9f + actor.transform.right * .8f + Vector3.up * .35f; cam.transform.LookAt(focus); Capture(cam, "play-close-" + samples.Count, 720, 720); }
                finally { cam.transform.SetPositionAndRotation(position, rotation); }
            }
            if (samples.Count < SampleTimes.Length) return;
            Capture(LabCamera(), "play-readable-224", 512, 224);
            bool passed = errors.Count == 0 && samples.All(s => s.finite && s.anchored) && samples.Any(s => s.phase == "Flying")
                && samples.Any(s => s.phase == "Landing") && samples.Last().leg == 1 && Vector3.Distance(samples[0].position, samples[5].position) > 5.9f
                && Mathf.Abs(Time.timeScale - 1) < .001f;
            File.WriteAllText(Path.Combine(Output, "play-validation.json"), JsonUtility.ToJson(new PlayReport { passed = passed, utc = DateTime.UtcNow.ToString("o"), samples = samples.ToArray(), errors = errors.ToArray() }, true));
            recording = false; message = passed ? "Native flight and both tree landings passed" : "Native Raven checks need inspection";
            EditorApplication.isPlaying = false;
        }
        private static void BeginMovie()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Movie sampling requires Edit Mode");
            if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Path.Combine(Output, "frames")); movieFrame = 0; movie = true; message = "Capturing continuous travel at 40 fps, character poses at 8 fps";
        }
        [MenuItem("Dark Fantasy/Necromancer/Raven/4 Capture Wingbeat Closeup")]
        public static void CaptureWingbeat()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Closeup sampling requires Edit Mode");
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Unsaved scene edits must be preserved before opening Raven laboratory");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var actor = UnityEngine.Object.FindAnyObjectByType<RavenFlightLabPreview>();
            var camera = LabCamera(); var position = camera.transform.position; var rotation = camera.transform.rotation;
            float previousTime = actor.Elapsed;
            Directory.CreateDirectory(Path.Combine(Output, "cycle"));
            try
            {
                actor.ApplyTime(3.25f);
                Vector3 fixedPosition = actor.transform.position;
                Vector3 focus = fixedPosition + Vector3.up * .25f;
                camera.transform.position = focus + actor.transform.forward * 2.65f + actor.transform.right * 1.25f + Vector3.up * .55f;
                camera.transform.LookAt(focus);
                for (int frame = 0; frame < RavenFlightLabPreview.PoseFps; frame++)
                {
                    actor.ApplyTime(3.25f + frame / (float)RavenFlightLabPreview.PoseFps);
                    // Lock travel only in this rig closeup so the repeated wingbeat stays in frame.
                    actor.transform.position = fixedPosition;
                    Capture(camera, "cycle/frame-" + frame.ToString("D3"), 640, 640);
                }
                message = "Native wingbeat closeup captured: eight held poses";
            }
            finally { actor.ApplyTime(previousTime); camera.transform.SetPositionAndRotation(position, rotation); }
        }
        private static void RecordMovieFrame()
        {
            try
            {
                var actor = UnityEngine.Object.FindAnyObjectByType<RavenFlightLabPreview>(); actor.ApplyTime(movieFrame / (float)MovieFps);
                Capture(LabCamera(), "frames/frame-" + movieFrame.ToString("D3"), 768, 432); movieFrame++;
                if (movieFrame < MovieFrames) return;
                movie = false; actor.ApplyTime(0); message = "Native sequence captured: 800 frames, 8 fps poses"; ExportPackage();
            }
            catch (Exception ex) { movie = false; message = ex.ToString(); Debug.LogException(ex); }
        }
        private static void RegisterCallbacks()
        {
            testApi = ScriptableObject.CreateInstance<TestRunnerApi>(); testApi.hideFlags = HideFlags.HideAndDontSave; testApi.RegisterCallbacks(new Results());
        }
        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor x) { } public void TestStarted(ITestAdaptor x) { } public void TestFinished(ITestResultAdaptor x) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                TestRunnerApi.SaveResultToFile(result, Path.Combine(Output, "editmode-tests.xml"));
                SessionState.SetBool(TestsKey, false); message = "Raven native tests: " + result.ResultState;
                if (result.TestStatus == TestStatus.Passed && SessionState.GetBool(AutoPlayKey, false))
                {
                    SessionState.SetBool(AutoPlayKey, false); SessionState.SetFloat(PlayAfterKey, (float)EditorApplication.timeSinceStartup + 4);
                    File.WriteAllText(Path.Combine(Output, "request.txt"), "play");
                }
            }
        }
        public static void RunTests(bool autoplay)
        {
            SessionState.SetBool(TestsKey, true); SessionState.SetBool(AutoPlayKey, autoplay); if (!testApi) RegisterCallbacks();
            testApi.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, groupNames = new[] { "^DarkFantasy.EditorTests.RavenFlightLabTests" } }));
        }
        [MenuItem("Dark Fantasy/Necromancer/Raven/3 Export Flight Laboratory")]
        public static void ExportPackage()
        {
            var paths = AssetDatabase.FindAssets("", new[] { AssetRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !AssetDatabase.IsValidFolder(p)).Concat(new[] { ScenePath, PrefabPath, "Assets/Game/Scripts/Tests/RavenFlightLabPreview.cs" }).Distinct().ToArray();
            AssetDatabase.ExportPackage(paths, Path.Combine(Output, "RavenFlightLab.unitypackage"), ExportPackageOptions.Default);
            message = "Raven flight laboratory exported";
        }
    }
}
