using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Runs the full EditMode suite and writes a one-line summary plus every failed test's
    /// full name to <c>Temp/test_results.txt</c> — the file IS the report, so any agent
    /// bridge that can only execute menu items and read files can still verify the suite.
    /// The Unity AI relay's sandbox refuses to drive <see cref="TestRunnerApi"/> from
    /// dynamically compiled code (it counts as user interaction), which is why this lives
    /// here as a real menu item instead.
    /// </summary>
    public static class EditModeTestsToFile
    {
        private const string ResultPath = "Temp/test_results.txt";

        [MenuItem("Dark Fantasy/Run EditMode Tests To File")]
        public static void Run()
        {
            if (File.Exists(ResultPath))
            {
                File.Delete(ResultPath);
            }

            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new ResultWriter());
            var filter = new Filter { testMode = TestMode.EditMode };
            api.Execute(new ExecutionSettings(filter));
            Debug.Log("EditModeTestsToFile: run started, results land in " + ResultPath);
        }

        private class ResultWriter : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                var sb = new StringBuilder();
                sb.AppendLine(
                    "PASSED=" + result.PassCount
                    + " FAILED=" + result.FailCount
                    + " SKIPPED=" + result.SkipCount);
                Collect(result, sb);
                File.WriteAllText(ResultPath, sb.ToString());
                Debug.Log("EditModeTestsToFile: " + sb.ToString().Split('\n')[0]);
            }

            private static void Collect(ITestResultAdaptor result, StringBuilder sb)
            {
                if (!result.HasChildren)
                {
                    if (result.TestStatus == TestStatus.Failed)
                    {
                        sb.AppendLine("FAIL: " + result.FullName);
                    }

                    return;
                }

                foreach (ITestResultAdaptor child in result.Children)
                {
                    Collect(child, sb);
                }
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result) { }
        }
    }
}
