using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
namespace UHPA.Playground.Tests
{
    public sealed class BaselineRecordingTests
    {
        [Serializable]
        private sealed class Recording
        {
            public string scenario; public float displacement; public int dropped; public LabSample[] samples;
        }
        [Test]
        public void FixedStepGroundRunProducesBoundedTelemetry()
        {
            var floor = new GameObject("Owned baseline floor");
            var actor = new GameObject("Owned baseline actor");
            var host = new GameObject("Owned baseline runner");
            var scenario = ScriptableObject.CreateInstance<LabScenarioDefinition>();
            try
            {
                floor.transform.position = new Vector3(1000, -.5f, 0);
                floor.AddComponent<BoxCollider>().size = new Vector3(20, 1, 20);
                actor.transform.position = new Vector3(1000, 1.1f, 0);
                actor.AddComponent<CharacterController>();
                var runner = host.AddComponent<LabScenarioRunner>();
                scenario.Configure(2, Vector3.right, 0, false);
                UnityEngine.Physics.SyncTransforms();
                runner.Start(scenario, actor);
                for (int i = 0; i < 120; i++)
                    runner.Tick(1f / 60f);
                Assert.That(runner.Running, Is.False);
                Assert.That(runner.Recorder.Count, Is.EqualTo(120));
                Assert.That(runner.Recorder.Dropped, Is.Zero);
                Assert.That(actor.transform.position.x, Is.GreaterThan(1001.9f));
                var record = new Recording { scenario = "2s fixed-step grounded translation; no animation", displacement = actor.transform.position.x - 1000, dropped = runner.Recorder.Dropped, samples = runner.Recorder.ToArray() };
                var folder = Path.GetFullPath("output/uhpa/runs/stage-1-baseline");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "samples.json"), JsonUtility.ToJson(record, true));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); UnityEngine.Object.DestroyImmediate(actor); UnityEngine.Object.DestroyImmediate(floor); UnityEngine.Object.DestroyImmediate(scenario); }
        }
    }
}
