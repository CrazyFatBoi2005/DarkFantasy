using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
namespace UHPA.Playground.Tests
{
    public sealed class ScenarioLifecycleTests
    {
        private static Type Require(string name)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UHPA.Playground." + name)).FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, name);
            return t;
        }
        private static object Scenario()
        {
            var t = Require("LabScenarioDefinition");
            var s = ScriptableObject.CreateInstance(t);
            t.GetMethod("Configure").Invoke(s, new object[] { 1f, new Vector3(1, 0, 0), 0f, true });
            return s;
        }
        [Test]
        public void StopRestoresBorrowedState()
        {
            var motorType = Require("LabCharacterMotor");
            var runnerType = Require("LabScenarioRunner");
            var actor = new GameObject("Lifecycle actor");
            var host = new GameObject("Scenario host");
            UnityEngine.Object scenario = null;
            try
            {
                actor.transform.position = new Vector3(3, 2, 1);
                actor.AddComponent<CharacterController>();
                var motor = (Behaviour)actor.AddComponent(motorType);
                motor.enabled = false;
                var runner = host.AddComponent(runnerType);
                scenario = (UnityEngine.Object)Scenario();
                var id = runnerType.GetMethod("Start", new[] { scenario.GetType(), typeof(GameObject) }).Invoke(runner, new object[] { scenario, actor });
                runnerType.GetMethod("Tick").Invoke(runner, new object[] { .1f });
                runnerType.GetMethod("Stop").Invoke(runner, new[] { id });
                Assert.That(motor.enabled, Is.False);
                Assert.That(actor.transform.position, Is.EqualTo(new Vector3(3, 2, 1)));
            }
            finally { UnityEngine.Object.DestroyImmediate(actor); UnityEngine.Object.DestroyImmediate(host); if (scenario != null) UnityEngine.Object.DestroyImmediate(scenario); }
        }
        [Test]
        public void InterruptedRunRemovesSubscriptions()
        {
            var t = Require("LabScenarioRunner");
            var actor = new GameObject("Interrupted actor");
            var host = new GameObject("Interrupted runner");
            UnityEngine.Object scenario = null;
            try
            {
                actor.AddComponent<CharacterController>();
                var runner = (Behaviour)host.AddComponent(t);
                scenario = (UnityEngine.Object)Scenario();
                t.GetMethod("Start", new[] { scenario.GetType(), typeof(GameObject) }).Invoke(runner, new object[] { scenario, actor });
                runner.enabled = false;
                Assert.That((bool)t.GetProperty("Running").GetValue(runner), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(actor); UnityEngine.Object.DestroyImmediate(host); if (scenario != null) UnityEngine.Object.DestroyImmediate(scenario); }
        }
        [Test]
        public void TwoActorsIgnoreSharedKeyboard()
        {
            var t = Require("LabCharacterMotor");
            var commandType = Require("LabMotionCommand");
            var a = new GameObject("A");
            var b = new GameObject("B");
            try
            {
                a.transform.position = new Vector3(-4, 2, 0);
                b.transform.position = new Vector3(4, 2, 0);
                a.AddComponent<CharacterController>();
                b.AddComponent<CharacterController>();
                var ma = a.AddComponent(t);
                b.AddComponent(t);
                var before = b.transform.position;
                var command = Activator.CreateInstance(commandType, new object[] { new Vector3(1, 0, 0), 0f });
                t.GetMethod("Step").Invoke(ma, new[] { command, (object).1f });
                Assert.That(a.transform.position.x, Is.GreaterThan(-4f));
                Assert.That(b.transform.position, Is.EqualTo(before));
            }
            finally { UnityEngine.Object.DestroyImmediate(a); UnityEngine.Object.DestroyImmediate(b); }
        }
        [Test]
        public void ScenarioCommandsRepeatAtFixedStep()
        {
            var t = Require("LabScenarioDefinition");
            var scenario = (UnityEngine.Object)Scenario();
            try
            {
                var method = t.GetMethod("CommandAt");
                var first = method.Invoke(scenario, new object[] { .5f });
                var second = method.Invoke(scenario, new object[] { .5f });
                Assert.That(first.Equals(second), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(scenario); }
        }
    }
}
