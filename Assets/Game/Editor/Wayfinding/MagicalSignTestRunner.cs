using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
 [InitializeOnLoad] public static class MagicalSignTestRunner
 {
  const string Output="output/magical-sign-v2";
  static TestRunnerApi api;
  static MagicalSignTestRunner(){EditorApplication.update+=Poll;}
  static void Poll(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(Output+"/tests.request"))return;File.Delete(Output+"/tests.request");api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new Results());api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{"DarkFantasy.EditorTests.MagicalWayfindingSignTests","DarkFantasy.EditorTests.MagicalGlyphLabelTests","DarkFantasy.EditorTests.MagicalSignLabelFacingTests","DarkFantasy.EditorTests.RuneFreightLiftCargoTests","DarkFantasy.EditorTests.FranksConveyorTests"}}));}
  sealed class Results:ICallbacks {
   public void RunStarted(ITestAdaptor testsToRun){} public void TestStarted(ITestAdaptor test){} public void TestFinished(ITestResultAdaptor result){}
   public void RunFinished(ITestResultAdaptor result){TestRunnerApi.SaveResultToFile(result,Output+"/tests.xml");File.WriteAllText(Output+"/tests.txt",result.ResultState+" passed="+result.PassCount+" failed="+result.FailCount);}
  }
 }
}
