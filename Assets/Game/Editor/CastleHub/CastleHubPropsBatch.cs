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
        static TestRunnerApi testRunner;
        public static void Run()
        {
            try
            {
                Directory.CreateDirectory(Output+"/before");Directory.CreateDirectory(Output+"/after");
                Directory.CreateDirectory(Output+"/rollback");
                foreach(string source in new[]{CastleHubAuthoring.ScenePath,CastleHubAuthoring.PrefabPath})
                    File.Copy(source,Output+"/rollback/"+Path.GetFileName(source),true);
                foreach(string folder in new[]{"Meshes","Materials"})
                {
                    Directory.CreateDirectory(Output+"/rollback/"+folder);
                    foreach(string source in Directory.GetFiles(CastleHubAuthoring.Root+"/"+folder))
                        File.Copy(source,Output+"/rollback/"+folder+"/"+Path.GetFileName(source),true);
                }
                EditorSceneManager.OpenScene(CastleHubAuthoring.ScenePath);
                var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                File.WriteAllLines(Output+"/native-before-hierarchy.txt",scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Select(t=>t.name+" | "+t.position+" | "+string.Join(",",t.GetComponents<Component>().Where(c=>c).Select(c=>c.GetType().Name))));
                CastleHubAuthoring.CaptureReview();CopyCaptures("before");
                // Capture restores the player/door and temporary objects before this owned review scene is saved.
                EditorSceneManager.SaveScene(scene);
                CastleHubAuthoring.Build();
                AssetDatabase.SaveAssets();AssetDatabase.Refresh();
                CastleHubAuthoring.CaptureReview();CopyCaptures("after");
                var report=new List<string>();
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
