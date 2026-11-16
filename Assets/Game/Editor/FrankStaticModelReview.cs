using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    /// <summary>Fixed-purpose native-editor review for the static Frank asset.</summary>
    [InitializeOnLoad]
    public static class FrankStaticModelReview
    {
        private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "output/frank-concepts/2026-11-11/full-pipeline-static-v01");
        private static double next;
        private static string message = "Editor review connected";
        public const string AssetRoot = "Assets/Game/Art/Models/FrankReview";
        public const string PrefabPath = "Assets/Game/Prefabs/Frank_Static_Review.prefab";
        public const string ScenePath = "Assets/Game/Scenes/FrankStaticReview.unity";
        private const int ReviewLayer = 31;
        private static TestRunnerApi testApi;
        private static bool finishing;
        [Serializable] private sealed class Source
        {
            public string model;
            public string[] textures;
            public float previewHeight = 2.2f;
        }
        [Serializable] private sealed class Report
        {
            public string source, prefab, scene, shader, utc;
            public int triangles, vertices, renderers, materials, readableRendererIndex;
            public float previewHeight, groundY;
            public bool rigged, captured;
        }
        [Serializable] private sealed class State
        {
            public string project, message, utc;
            public bool playing, compiling, updating;
        }
        static FrankStaticModelReview() { EditorApplication.update += Tick; }
        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + .5;
            Directory.CreateDirectory(Output);
            string request = Path.Combine(Output, "unity-request.txt");
            // A queued authoring request must leave Play before a deferred compile
            // can consume it; otherwise isCompiling and Play can wait on each other.
            if (File.Exists(request) && EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating && File.Exists(request))
            {
                string command = File.ReadAllText(request).Trim();
                File.Delete(request);
                try
                {
                    if (command == "split") SplitMaster();
                    else if (command == "build") BuildReview();
                    else if (command == "capture") CaptureReview();
                    else if (command == "tests") RunTests();
                    else if (command == "finish") FinishReview();
                    else if (command == "status") message = "Editor ready";
                    else throw new InvalidOperationException("Unknown Frank review command: " + command);
                }
                catch (Exception e) { message = e.ToString(); Debug.LogException(e); }
            }
            File.WriteAllText(Path.Combine(Output, "unity-state.json"), JsonUtility.ToJson(new State {
                project = Application.dataPath, message = message, utc = DateTime.UtcNow.ToString("o"),
                playing = EditorApplication.isPlaying, compiling = EditorApplication.isCompiling, updating = EditorApplication.isUpdating
            }, true));
        }
        [MenuItem("Dark Fantasy/Frank/1 Split Master Sheet")]
        public static void SplitMaster()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before authoring Frank assets.");
            var sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!sheet.LoadImage(File.ReadAllBytes(Path.Combine(Output, "model-sheet.png")))) throw new IOException("Cannot read Frank master sheet");
            var pixels = sheet.GetPixels32();
            var active = new bool[sheet.width];
            for (int x = 0; x < sheet.width; x++)
            {
                int count = 0;
                for (int y = 0; y < sheet.height; y++)
                {
                    var p = pixels[y * sheet.width + x];
                    int high = Math.Max(p.r, Math.Max(p.g, p.b)), low = Math.Min(p.r, Math.Min(p.g, p.b));
                    if (high - low > 12 || high < 52) count++;
                }
                active[x] = count > 8;
            }
            // Bridge tiny internal gaps, while preserving the wide gaps between views.
            for (int x = 1; x < active.Length - 1; x++)
            {
                if (active[x] || !active[x - 1]) continue;
                int end = x;
                while (end < active.Length && !active[end]) end++;
                if (end - x < 20 && end < active.Length) for (int k = x; k < end; k++) active[k] = true;
            }
            var spans = new List<Vector2Int>();
            for (int x = 0; x < active.Length; x++)
            {
                if (!active[x]) continue;
                int start = x;
                while (x + 1 < active.Length && active[x + 1]) x++;
                if (x - start > 60) spans.Add(new Vector2Int(start, x));
            }
            if (spans.Count != 3) throw new InvalidOperationException("Expected three separated figures, found " + spans.Count);
            string[] names = { "front", "left", "back" };
            for (int i = 0; i < 3; i++)
            {
                int start = Math.Max(0, spans[i].x - 16), end = Math.Min(sheet.width, spans[i].y + 17);
                int width = end - start, size = sheet.height;
                if (width > size) throw new InvalidOperationException("Figure wider than square input frame");
                var output = new Texture2D(size, size, TextureFormat.RGB24, false);
                var data = new Color32[size * size];
                for (int k = 0; k < data.Length; k++) data[k] = pixels[0];
                int pad = (size - width) / 2;
                for (int y = 0; y < size; y++) Array.Copy(pixels, y * sheet.width + start, data, y * size + pad, width);
                output.SetPixels32(data); output.Apply(false);
                File.WriteAllBytes(Path.Combine(Output, "reference-" + names[i] + ".png"), output.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(output);
            }
            UnityEngine.Object.DestroyImmediate(sheet);
            message = "Split three orthographic inputs in Unity: front, left, back";
            Debug.Log("[DarkFantasy] Frank: generated 3 same-scale model references through native Texture2D.");
        }
        public static Bounds VisualBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("No model renderers: " + root.name);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
        private static void SetLayer(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ReviewLayer;
        }
        private static int ReadableIndex()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new InvalidOperationException("Active pipeline is not URP");
            var data = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            for (int i = 0; i < data.arraySize; i++)
            {
                var item = data.GetArrayElementAtIndex(i).objectReferenceValue;
                if (item && item.name.IndexOf("Readable", StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            throw new InvalidOperationException("Readable game renderer is not registered in the active pipeline");
        }
        private static Source ReadSource()
        {
            var source = JsonUtility.FromJson<Source>(File.ReadAllText(Path.Combine(Output, "model-source.json")));
            if (source == null || source.previewHeight < 1 || source.previewHeight > 4 || source.textures == null || source.textures.Length == 0)
                throw new InvalidOperationException("Invalid static review source");
            return source;
        }
        private static string ProjectFile(string path)
        {
            string project = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string resolved = Path.GetFullPath(Path.Combine(project, path));
            if (!resolved.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Frank review source must stay in project workspace");
            return resolved;
        }
        [MenuItem("Dark Fantasy/Frank/2 Build Static Unity Review")]
        public static void BuildReview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before building review");
            var source = ReadSource();
            Directory.CreateDirectory(AssetRoot);
            File.Copy(ProjectFile(source.model), AssetRoot + "/Frank.glb", true);
            for (int i = 0; i < source.textures.Length; i++) File.Copy(ProjectFile(source.textures[i]), AssetRoot + "/Frank_Albedo_" + i + ".png", true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var shader = Shader.Find("DarkFantasy/Readable/Matte Study");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Project matte shader is unavailable or has errors");
            var mats = new Material[source.textures.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string path = AssetRoot + "/Frank_Albedo_" + i + ".png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
                importer.filterMode = FilterMode.Point; importer.wrapMode = TextureWrapMode.Clamp;
                // Reduced atlas levels blend light skin and fur into the dark coat at UV seams.
                importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                string materialPath = AssetRoot + "/Frank_Matte_" + i + ".mat";
                mats[i] = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (!mats[i]) { mats[i] = new Material(shader); AssetDatabase.CreateAsset(mats[i], materialPath); }
                mats[i].shader = shader; mats[i].SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                mats[i].SetColor("_BaseColor", Color.white); mats[i].SetFloat("_Surface", 0);
                mats[i].SetFloat("_MetalResponse", 0); mats[i].SetFloat("_SkinWrap", .15f);
                // Meshy exports double-sided surfaces; preserve that import contract.
                mats[i].SetFloat("_Cull", 0);
                EditorUtility.SetDirty(mats[i]);
            }
            var previousLab = SceneManager.GetSceneByPath(ScenePath);
            if (previousLab.IsValid() && previousLab.isLoaded) EditorSceneManager.CloseScene(previousLab, true);
            var lab = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(lab);
            var root = new GameObject("Frank_Static_Review");
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(AssetRoot + "/Frank.glb");
            if (!imported) throw new InvalidOperationException("glTFast did not import Frank as a GameObject");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(imported, root.transform);
            visual.name = "Frank_Visual";
            var materialMap = new Dictionary<Material, Material>();
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var assigned = renderer.sharedMaterials;
                for (int i = 0; i < assigned.Length; i++)
                {
                    if (!assigned[i]) throw new InvalidOperationException("Imported renderer has an empty material slot");
                    if (!materialMap.ContainsKey(assigned[i]))
                    {
                        if (materialMap.Count >= mats.Length) throw new InvalidOperationException("More source materials than supplied atlases");
                        materialMap.Add(assigned[i], mats[materialMap.Count]);
                    }
                    assigned[i] = materialMap[assigned[i]];
                }
                renderer.sharedMaterials = assigned;
            }
            var bounds = VisualBounds(visual);
            visual.transform.localScale *= source.previewHeight / bounds.size.y;
            bounds = VisualBounds(visual);
            visual.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            SetLayer(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            root.transform.position = new Vector3(.9f, 0, 0);
            var watcher = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            var rig = watcher ? watcher.GetComponent<DarkFantasy.Locomotion.WatcherUhpaLocomotion>() : null;
            if (!rig || !rig.Model) throw new InvalidOperationException("Actual Watcher comparison model unavailable");
            var neighbour = UnityEngine.Object.Instantiate(rig.Model.gameObject);
            neighbour.name = "Watcher_ActualGameReference";
            foreach (var script in neighbour.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            SetLayer(neighbour); bounds = VisualBounds(neighbour);
            neighbour.transform.position += new Vector3(-1.25f - bounds.center.x, -bounds.min.y, -bounds.center.z);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Review_Ground"; floor.layer = ReviewLayer;
            floor.transform.position = new Vector3(0, -.055f, 0); floor.transform.localScale = new Vector3(8, .1f, 7);
            var floorMat = new Material(shader); floorMat.SetFloat("_Surface", 0); floorMat.SetColor("_BaseColor", new Color(.19f,.18f,.16f));
            string floorPath = AssetRoot + "/Review_Ground.mat";
            var existingFloor = AssetDatabase.LoadAssetAtPath<Material>(floorPath);
            if (existingFloor) { EditorUtility.CopySerialized(floorMat, existingFloor); UnityEngine.Object.DestroyImmediate(floorMat); floorMat = existingFloor; }
            else AssetDatabase.CreateAsset(floorMat, floorPath);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            var camera = new GameObject("Frank_Review_Camera").AddComponent<Camera>();
            camera.cullingMask = 1 << ReviewLayer; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f,.13f,.15f); camera.fieldOfView = 35; camera.nearClipPlane = .02f; camera.farClipPlane = 25;
            camera.allowMSAA = false; camera.GetUniversalAdditionalCameraData().SetRenderer(ReadableIndex());
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.transform.position = new Vector3(0, 1.2f, 4.2f); camera.transform.LookAt(new Vector3(0, 1.08f, 0));
            var studio = new GameObject("Frank_Studio_Key").AddComponent<Light>(); studio.type = LightType.Directional;
            studio.intensity = 1.4f; studio.color = new Color(1,.92f,.8f); studio.cullingMask = 1 << ReviewLayer; studio.transform.rotation = Quaternion.Euler(35,-25,0);
            var fill = new GameObject("Frank_Studio_Fill").AddComponent<Light>(); fill.type = LightType.Point;
            fill.range = 7; fill.intensity = 12; fill.color = new Color(.82f,.88f,1); fill.cullingMask = 1 << ReviewLayer;
            fill.transform.position = new Vector3(.9f,1.8f,1.8f);
            var lantern = new GameObject("Frank_Lantern_Key").AddComponent<Light>(); lantern.type = LightType.Point;
            lantern.range = 7; lantern.intensity = 4; lantern.color = new Color(1,.55f,.22f); lantern.cullingMask = 1 << ReviewLayer;
            lantern.transform.position = new Vector3(1.5f, 1.65f, 1.6f); lantern.enabled = false;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.16f,.17f,.20f); RenderSettings.fog = false;
            EditorSceneManager.SaveScene(lab, ScenePath); AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            message = "Static prefab and isolated additive Unity review scene built";
            Debug.Log("[DarkFantasy] Frank: static prefab built, " + mats.Length + " project matte materials; existing farm was not saved.");
        }
        private static void Capture(Camera camera, string name, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, antiAliasing = 1 };
            target.Create();
            var previous = RenderTexture.active;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0,0,width,height),0,0); image.Apply();
            File.WriteAllBytes(Path.Combine(Output, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
        [MenuItem("Dark Fantasy/Frank/3 Capture Game Renderer")]
        public static void CaptureReview()
        {
            var lab = SceneManager.GetSceneByPath(ScenePath);
            if (!lab.IsValid() || !lab.isLoaded) throw new InvalidOperationException("Build the Frank review scene first");
            SceneManager.SetActiveScene(lab);
            var roots = lab.GetRootGameObjects();
            var frank = roots.First(g => g.name == "Frank_Static_Review");
            var camera = roots.First(g => g.name == "Frank_Review_Camera").GetComponent<Camera>();
            var studio = roots.First(g => g.name == "Frank_Studio_Key").GetComponent<Light>();
            var fill = roots.First(g => g.name == "Frank_Studio_Fill").GetComponent<Light>();
            var lantern = roots.First(g => g.name == "Frank_Lantern_Key").GetComponent<Light>();
            var foreignLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.gameObject.scene != lab).ToArray();
            var enabled = foreignLights.Select(l => l.enabled).ToArray();
            var ambient = RenderSettings.ambientLight; var cp = camera.transform.position; var cr = camera.transform.rotation;
            try
            {
                foreach (var light in foreignLights) light.enabled = false;
                studio.enabled = true; fill.enabled = true; lantern.enabled = false; Capture(camera,"unity-studio-224",512,224);
                studio.enabled = false; fill.enabled = false; lantern.enabled = true; RenderSettings.ambientLight = new Color(.025f,.03f,.04f); Capture(camera,"unity-lantern-224",512,224);
                studio.enabled = true; fill.enabled = true; lantern.enabled = false; RenderSettings.ambientLight = ambient;
                var b = VisualBounds(frank); var head = new Vector3(b.center.x,b.min.y+b.size.y*.87f,b.center.z);
                camera.transform.position = head + Vector3.forward * 1.45f; camera.transform.LookAt(head); Capture(camera,"unity-face",640,640);
                camera.transform.position = head + Vector3.right * 1.45f; camera.transform.LookAt(head); Capture(camera,"unity-profile",640,640);
                camera.transform.position = head + Vector3.left * 1.45f; camera.transform.LookAt(head); Capture(camera,"unity-other-profile",640,640);
            }
            finally
            {
                for (int i=0;i<foreignLights.Length;i++) if (foreignLights[i]) foreignLights[i].enabled = enabled[i];
                RenderSettings.ambientLight = ambient; studio.enabled = true; fill.enabled = true; lantern.enabled = false;
                camera.transform.SetPositionAndRotation(cp,cr);
            }
            var source = ReadSource(); var bounds = VisualBounds(frank);
            var filters = frank.GetComponentsInChildren<MeshFilter>(true);
            var report = new Report { source=source.model,prefab=PrefabPath,scene=ScenePath,utc=DateTime.UtcNow.ToString("o"),
                shader="DarkFantasy/Readable/Matte Study",triangles=filters.Sum(f=>f.sharedMesh.triangles.Length/3),vertices=filters.Sum(f=>f.sharedMesh.vertexCount),
                renderers=frank.GetComponentsInChildren<Renderer>(true).Length, materials=source.textures.Length,readableRendererIndex=ReadableIndex(),
                previewHeight=bounds.size.y,groundY=bounds.min.y,rigged=false,captured=true };
            File.WriteAllText(Path.Combine(Output,"unity-report.json"),JsonUtility.ToJson(report,true));
            message="Captured native Unity studio/lantern 512x224 and face/both profiles";
            Debug.Log("[DarkFantasy] Frank: captured 5 native game-renderer review images, " + report.triangles + " triangles.");
        }
        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor value) { }
            public void TestStarted(ITestAdaptor value) { }
            public void TestFinished(ITestResultAdaptor value) { }
            public void RunFinished(ITestResultAdaptor value)
            {
                TestRunnerApi.SaveResultToFile(value,Path.Combine(Output,"native-editmode-tests.xml"));
                message="Native EditMode tests: " + value.ResultState;
                Debug.Log("[DarkFantasy] Frank: " + message);
                if (finishing && value.TestStatus == TestStatus.Passed)
                {
                    finishing = false;
                    // Package dependencies remain managed by the project's manifest.
                    var assets = AssetDatabase.GetDependencies(PrefabPath,true)
                        .Concat(new[] { "Assets/Game/Rendering/Readable/ReadableLighting.hlsl", "Assets/Game/Rendering/Readable/ReadablePsx.hlsl" })
                        .Distinct()
                        .Where(path => path.StartsWith("Assets/",StringComparison.Ordinal)).ToArray();
                    AssetDatabase.ExportPackage(assets,
                        Path.Combine(Output,"Frank_Static_Review.unitypackage"),ExportPackageOptions.Default);
                    message = "Static Frank review complete: native captures, passing EditMode checks, exported unitypackage";
                    Debug.Log("[DarkFantasy] Frank: " + message);
                }
            }
        }
        [MenuItem("Dark Fantasy/Frank/4 Run Native Asset Checks")]
        public static void RunTests()
        {
            testApi=ScriptableObject.CreateInstance<TestRunnerApi>();testApi.RegisterCallbacks(new Results());
            testApi.Execute(new ExecutionSettings(new Filter {testMode=TestMode.EditMode,groupNames=new[]{"^DarkFantasy.EditorTests.FrankStaticModelTests"}}));
        }
        [MenuItem("Dark Fantasy/Frank/5 Finalize Static Review")]
        public static void FinishReview()
        {
            var dependencies = new HashSet<string>(AssetDatabase.GetDependencies(PrefabPath,true)
                .Concat(AssetDatabase.GetDependencies(ScenePath,true)));
            for (int i=ReadSource().textures.Length;i<4;i++)
            {
                foreach(string path in new[]{AssetRoot+"/Frank_Albedo_"+i+".png",AssetRoot+"/Frank_Matte_"+i+".mat"})
                    if (!dependencies.Contains(path) && AssetDatabase.LoadMainAssetAtPath(path)) AssetDatabase.DeleteAsset(path);
            }
            CaptureReview(); finishing=true; RunTests();
        }
    }
}
