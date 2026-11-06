using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    public sealed class ScenarioOwnershipTests
    {
        [UnityTest]
        public IEnumerator SameFrameRestartKeepsLiveOwnedControllers()
        {
            var actor = new GameObject("Restart scenario actor");
            var host = new GameObject("Restart runner");
            var scenario = ScriptableObject.CreateInstance<LabScenarioDefinition>();
            try
            {
                actor.transform.position = new Vector3(200, 2, 0);
                scenario.Configure(10, Vector3.zero, 0, true);
                var runner = host.AddComponent<LabScenarioRunner>();
                runner.Start(scenario, actor);
                var second = runner.Start(scenario, actor);
                yield return null;
                runner.Tick(.02f);
                Assert.That(runner.Running, Is.True, "Restart reused components queued for destruction.");
                Assert.That(actor.GetComponent<LabCharacterMotor>(), Is.Not.Null);
                runner.Stop(second);
                yield return null;
                Assert.That(actor.GetComponent<CharacterController>(), Is.Null);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(host); Object.DestroyImmediate(scenario); }
        }
        [UnityTest]
        public IEnumerator PlainActorDoesNotKeepTheControllersCreatedByARun()
        {
            var actor = new GameObject("Plain scenario actor");
            var host = new GameObject("Owned runner");
            var scenario = ScriptableObject.CreateInstance<LabScenarioDefinition>();
            try
            {
                actor.transform.position = new Vector3(200, 2, 0);
                scenario.Configure(1, Vector3.zero, 0, true);
                var runner = host.AddComponent<LabScenarioRunner>();
                var id = runner.Start(scenario, actor);
                runner.Stop(id);
                yield return null;
                Assert.That(actor.GetComponent<LabCharacterMotor>(), Is.Null);
                Assert.That(actor.GetComponent<CharacterController>(), Is.Null);
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(host); Object.DestroyImmediate(scenario); }
        }
    }
}
