using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class CastleHubPropsBatch
    {
        const string Output="output/castle-hub-props";
        const string CarpetRoot = "One central worn carpet";
        const string Rollback = Output + "/rollback";
        static readonly string[] UpdatedBatches = {
            "Combined_Black_iron.asset", "Combined_Damp_foundation_stone.asset", "Combined_Weathered_limestone.asset"
        };
        static TestRunnerApi testRunner;
        public static void Run()
        {
            try
            {
                Directory.CreateDirectory(Output+"/before");Directory.CreateDirectory(Output+"/after");
                Directory.CreateDirectory(Rollback);
                EditorSceneManager.OpenScene(CastleHubAuthoring.ScenePath);
                if (!EnvironmentRoot().transform.Find(CarpetRoot + "/Authored carpet visual fit"))
                    throw new InvalidOperationException("Run the before/after migration on the original CastleHub layout.");
                foreach(string source in new[]{CastleHubAuthoring.ScenePath,CastleHubAuthoring.PrefabPath})
                    File.Copy(source,Path.Combine(Rollback,Path.GetFileName(source)),true);
                foreach(string folder in new[]{"Meshes","Materials"})
                {
                    Directory.CreateDirectory(Path.Combine(Rollback,folder));
                    foreach(string source in Directory.GetFiles(CastleHubAuthoring.Root+"/"+folder))
                        File.Copy(source,Path.Combine(Rollback,folder,Path.GetFileName(source)),true);
                }
                EditorSceneManager.OpenScene(CastleHubAuthoring.ScenePath);
                var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var collisionBefore = CollisionFootprint();
                var heapMeshesBefore = LanternHeapMeshes();
                if (heapMeshesBefore.Length != 1)
                    throw new InvalidOperationException("Expected one base lantern heap mesh.");
                File.WriteAllLines(Output+"/native-before-hierarchy.txt",scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Select(t=>t.name+" | "+t.position+" | "+string.Join(",",t.GetComponents<Component>().Where(c=>c).Select(c=>c.GetType().Name))));
                CastleHubAuthoring.CaptureReview();CopyCaptures("before");
                BuildAndApplyPropReplacements();
                EditorSceneManager.OpenScene(CastleHubAuthoring.ScenePath);
                if (!collisionBefore.SequenceEqual(CollisionFootprint()))
                    throw new InvalidOperationException("The rebuilt hub changed its collision footprint.");
                if (!heapMeshesBefore.SequenceEqual(LanternHeapMeshes()))
                    throw new InvalidOperationException("The rebuilt hub changed the geometry of the lantern heap.");
                CastleHubAuthoring.CaptureReview();CopyCaptures("after");
                CastleHubPropModels.ExportObjModels(Output+"/models-obj");
                var report=new List<string> { "Box collision footprint and lantern heap geometry match the base scene." };
                foreach(string name in CastleHubPropModels.Names)
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(CastleHubPropModels.Root+"/Prefabs/"+name+".prefab");
                    if(!prefab)throw new InvalidOperationException("Missing model "+name);
                    var mesh=prefab.GetComponent<MeshFilter>().sharedMesh;
                    int count=Enumerable.Range(0,mesh.subMeshCount).Sum(i=>(int)mesh.GetIndexCount(i)/3);
                    if(count>1000||mesh.vertexCount==0||mesh.uv.Length!=mesh.vertexCount)throw new InvalidOperationException("Invalid geometry "+name);
                    report.Add(name+" triangles="+count+" bounds="+mesh.bounds+" prefab="+AssetDatabase.GetAssetPath(prefab));
                    foreach(var mat in prefab.GetComponent<MeshRenderer>().sharedMaterials)
                    {
                        if(!mat||ShaderUtil.ShaderHasError(mat.shader))throw new InvalidOperationException("Invalid shader "+name);
                        var texture=(Texture2D)mat.mainTexture;
                        if(!texture||texture.width!=64||texture.height!=64||texture.filterMode!=FilterMode.Point)throw new InvalidOperationException("Invalid texture "+name);
                    }
                    Studio(prefab,name);
                }
                var env=AssetDatabase.LoadAssetAtPath<GameObject>(CastleHubAuthoring.PrefabPath);
                var instances=env.GetComponentsInChildren<Transform>(true).Where(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToArray();
                foreach(string name in CastleHubPropModels.Names)
                {
                    string path=CastleHubPropModels.Root+"/Prefabs/"+name+".prefab";
                    int count=instances.Count(t=>PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)==path);
                    int expected=name=="HallColumn"?10:name=="PortalGuardian"?2:1;
                    if(count!=expected)throw new InvalidOperationException(name+" instances="+count+" expected="+expected);
                    report.Add(name+" instances="+count);
                }
                File.WriteAllLines(Output+"/model-validation.txt",report);
                File.WriteAllText(Output+"/build-complete.txt","Native build, reference, budget, texture and placement checks passed.");
                Debug.Log("[DarkFantasy] Castle hub prop replacement and native validation completed.");
                testRunner=ScriptableObject.CreateInstance<TestRunnerApi>();
                testRunner.RegisterCallbacks(new Results());
                testRunner.Execute(new ExecutionSettings(new Filter { testMode=TestMode.EditMode, testNames=new[]{"DarkFantasy.EditorTests.CastleHubAssemblyTests","DarkFantasy.EditorTests.PortalVfxPrefabTests","DarkFantasy.EditorTests.ReadableRendererTests"} }));
            }
            catch(Exception exception)
            {
                Debug.LogException(exception);Directory.CreateDirectory(Output);File.WriteAllText(Output+"/failure.txt",exception.ToString());EditorApplication.Exit(1);
            }
        }
        sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                TestRunnerApi.SaveResultToFile(result,Output+"/editmode-results.xml");
                File.WriteAllText(Output+"/tests.txt",result.ResultState+" passed="+result.PassCount+" failed="+result.FailCount+" skipped="+result.SkipCount);
                int exitCode=result.FailCount==0&&result.PassCount>0?0:1;
                EditorApplication.delayCall+=()=>EditorApplication.Exit(exitCode);
            }
        }
        static void BuildAndApplyPropReplacements()
        {
            (string name, Vector3 position, Quaternion rotation, bool carpet)[] placements;
            try
            {
                // Generate the affected material batches and discover placement poses with the canonical authoring tool.
                // The broad rebuild is scratch: do not keep its incidental scene, light or lantern changes.
                CastleHubAuthoring.Build();
                placements = EnvironmentRoot().GetComponentsInChildren<Transform>(true)
                    .Where(t => CastleHubPropModels.Names.Contains(t.name)
                        && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                    .Select(t => (t.name, t.localPosition, t.localRotation, t.parent.name == CarpetRoot))
                    .ToArray();
                if (placements.Length != 15)
                    throw new InvalidOperationException($"Expected 15 placements, found {placements.Length}.");
            }
            catch
            {
                RestoreBaseFiles(false);
                throw;
            }

            RestoreBaseFiles(true);
            var root = PrefabUtility.LoadPrefabContents(CastleHubAuthoring.PrefabPath);
            try
            {
                foreach (string retired in new[] { "Closed entrance gates", "Square iron door | necromancer",
                    "Batched architecture | Floor_oak_C", "Batched architecture | Necromancer hammered iron",
                    "Batched architecture | Brass", "Batched architecture | Mail slot darkness",
                    CarpetRoot + "/Authored carpet visual fit" })
                {
                    var old = root.transform.Find(retired);
                    if (!old) throw new InvalidOperationException("Missing original hub object " + retired);
                    Object.DestroyImmediate(old.gameObject);
                }

                foreach (var placement in placements)
                    CastleHubPropModels.Place(placement.name, placement.carpet ? root.transform.Find(CarpetRoot)
                        : root.transform, placement.position, placement.rotation);

                if (!PrefabUtility.SaveAsPrefabAsset(root, CastleHubAuthoring.PrefabPath))
                    throw new IOException("Could not save the prop replacements to the shared environment.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void RestoreBaseFiles(bool keepPropBatches)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string path in new[] { CastleHubAuthoring.ScenePath, CastleHubAuthoring.PrefabPath })
                File.Copy(Path.Combine(Rollback, Path.GetFileName(path)), path, true);
            foreach (string folder in new[] { "Meshes", "Materials" })
                foreach (string source in Directory.GetFiles(Path.Combine(Rollback, folder)))
                {
                    string name = Path.GetFileName(source);
                    if (keepPropBatches && folder == "Meshes" && UpdatedBatches.Contains(name)) continue;
                    File.Copy(source, Path.Combine(CastleHubAuthoring.Root, folder, name), true);
                }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static GameObject EnvironmentRoot() =>
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                .Single(root => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) == CastleHubAuthoring.PrefabPath);

        static string[] CollisionFootprint() => EnvironmentRoot().GetComponentsInChildren<BoxCollider>()
            .Select(c => $"{Describe(c.bounds.center)}|{Describe(c.bounds.size)}|{c.isTrigger}")
            .OrderBy(id => id, StringComparer.Ordinal).ToArray();

        static string Describe(Vector3 v) =>
            FormattableString.Invariant($"{Mathf.RoundToInt(v.x * 1000)},{Mathf.RoundToInt(v.y * 1000)},{Mathf.RoundToInt(v.z * 1000)}");

        static Hash128[] LanternHeapMeshes() => EnvironmentRoot().GetComponentsInChildren<MeshFilter>()
            .Where(m => m.name == "Batched architecture | RingLantern")
            .Select(m => MeshGeometryHash(m.sharedMesh))
            .ToArray();

        static Hash128 MeshGeometryHash(Mesh mesh)
        {
            // Compare the actual combined geometry, not the persistent asset GUID reused by Build().
            var hash = new Hash128();
            var buffer = new List<Vector3>();
            mesh.GetVertices(buffer);
            hash.Append(buffer);
            hash.Append(mesh.GetIndices(0));
            return hash;
        }

        static void CopyCaptures(string stage)
        {
            foreach(string file in Directory.GetFiles("output/castle-hub-unity","*.png"))File.Copy(file,Output+"/"+stage+"/"+Path.GetFileName(file),true);
        }
        static void Studio(GameObject prefab,string name)
        {
            var root=Object.Instantiate(prefab);root.transform.position=new Vector3(2000,0,0);
            var camera=new GameObject("Temporary prop inspection camera").AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.10f,.11f,.13f);
            var renderer=root.GetComponent<Renderer>();var bounds=renderer.bounds;
            camera.orthographicSize=name=="CentralCarpet"?7:bounds.size.y*.60f;
            camera.transform.position=bounds.center+(name=="CentralCarpet"?new Vector3(7,16,-12):new Vector3(3,1,-8)).normalized*Mathf.Max(10,bounds.size.magnitude*2);
            camera.transform.LookAt(bounds.center);camera.nearClipPlane=.05f;camera.farClipPlane=100;
            var light=new GameObject("Temporary studio light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.6f;light.transform.rotation=Quaternion.Euler(35,-25,0);light.shadows=LightShadows.None;
            var ambient=RenderSettings.ambientLight;var probe=RenderSettings.ambientProbe;bool fog=RenderSettings.fog;
            try
            {
                RenderSettings.fog=false;RenderSettings.ambientLight=new Color(.34f,.36f,.40f);var sh=new SphericalHarmonicsL2();sh.AddAmbientLight(RenderSettings.ambientLight);RenderSettings.ambientProbe=sh;
                MagicalSignR4Review.Render(camera,Output+"/after/"+name+"-studio.png",768,1024,false);
            }
            finally
            {
                RenderSettings.ambientLight=ambient;RenderSettings.ambientProbe=probe;RenderSettings.fog=fog;
                Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(root);
            }
        }
    }
}
