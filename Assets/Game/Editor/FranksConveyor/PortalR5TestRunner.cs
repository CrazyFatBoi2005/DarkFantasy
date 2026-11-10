using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
namespace DarkFantasy.EditorTools {
 [InitializeOnLoad] public static class PortalR5TestRunner {
  const string Dir="output/portal-r5";static TestRunnerApi api;
  static PortalR5TestRunner(){EditorApplication.update+=Poll;}
  static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Dir+"/tests.request"))return;File.Delete(Dir+"/tests.request");api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new Results());api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{"DarkFantasy.EditorTests.VegetationWindTests","DarkFantasy.EditorTests.ReferenceOneCoastTests","DarkFantasy.EditorTests.FranksConveyorLookTests"}}));}
  sealed class Results:ICallbacks {public void RunStarted(ITestAdaptor t){}public void TestStarted(ITestAdaptor t){}public void TestFinished(ITestResultAdaptor r){}public void RunFinished(ITestResultAdaptor r){TestRunnerApi.SaveResultToFile(r,Dir+"/tests.xml");File.WriteAllText(Dir+"/tests.txt",r.ResultState+" passed="+r.PassCount+" failed="+r.FailCount);}}
 }
}
