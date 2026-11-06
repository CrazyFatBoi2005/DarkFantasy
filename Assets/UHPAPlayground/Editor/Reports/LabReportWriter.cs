using System;
using System.IO;
using UnityEngine;
namespace UHPA.Playground.Editor
{
    public static class LabReportWriter
    {
        [Serializable]
        private sealed class Report
        {
            public string unityVersion, fixturePath, scenario; public int dropped; public LabSample[] samples;
        }
        public static string Write(string fixturePath, string scenario, LabRecorder recorder)
        {
            if (recorder == null)
                throw new ArgumentNullException(nameof(recorder));
            var root = Path.GetFullPath(Application.dataPath + "/../output/uhpa/runs");
            var folder = Path.Combine(root, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff"));
            Directory.CreateDirectory(folder);
            var result = new Report { unityVersion = Application.unityVersion, fixturePath = fixturePath, scenario = scenario, dropped = recorder.Dropped, samples = recorder.ToArray() };
            var path = Path.Combine(folder, "samples.json");
            File.WriteAllText(path, JsonUtility.ToJson(result, true));
            return path;
        }
    }
}
