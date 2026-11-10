using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
namespace DarkFantasy.EditorTools {
 [InitializeOnLoad] public static class OvernightTestRunner {
  const string Dir="output/overnight-visual";static TestRunnerApi api;
  static OvernightTestRunner(){EditorApplication.update+=Poll;}
  static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||(!File.Exists(Dir+"/tests.request")&&!File.Exists(Dir+"/light-tests.request")))return;bool light=File.Exists(Dir+"/light-tests.request");File.Delete(Dir+"/light-tests.request");File.Delete(Dir+"/tests.request");UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new Results());api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=light?new[]{"DarkFantasy.EditorTests.OvernightVisualTests"}:new[]{"DarkFantasy.EditorTests.OvernightEnvironmentTests","DarkFantasy.EditorTests.OvernightVisualTests","DarkFantasy.EditorTests.DialogueRuntimeTests","DarkFantasy.EditorTests.DialoguePresentationTests","DarkFantasy.EditorTests.VegetationWindTests","DarkFantasy.EditorTests.FranksConveyorLookTests","DarkFantasy.EditorTests.FogRouteTests","DarkFantasy.EditorTests.FogSetupTests","DarkFantasy.EditorTests.TerrainRemodelTests","DarkFantasy.EditorTests.WaterCliffWavesTests"}}));}
  sealed class Results:ICallbacks {public void RunStarted(ITestAdaptor t){}public void TestStarted(ITestAdaptor t){}public void TestFinished(ITestResultAdaptor r){}public void RunFinished(ITestResultAdaptor r){TestRunnerApi.SaveResultToFile(r,Dir+"/tests.xml");File.WriteAllText(Dir+"/tests.txt",r.ResultState+" passed="+r.PassCount+" failed="+r.FailCount);}}
 }
}
