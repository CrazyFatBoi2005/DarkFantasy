using UnityEditor.TestTools;
using NUnit.Framework;
using System.Collections;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using DarkFantasy.Noise;
namespace DarkFantasy.EditorTests
{
    public class NoiseChannelTests
    {
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        [Test] public void InvalidEventsAreRejectedWithoutNotification()
        {
            var go = new GameObject("channel");
            try
            {
                var channel = go.AddComponent<NoiseChannel>();
                int calls = 0; channel.Confirmed += _ => calls++;
                Assert.IsFalse(channel.Confirm(new NoiseEvent("source", Vector3.zero, 0, float.NaN)));
                Assert.IsFalse(channel.Confirm(new NoiseEvent("source", new Vector3(float.NaN, 0, 0), 0, 1)));
                Assert.IsFalse(channel.Submit(new NoiseEvent("source", Vector3.zero, 0, 2)));
                Assert.AreEqual(0, calls);
            }
            finally { Object.DestroyImmediate(go); }
        }
        [UnityTest] public IEnumerator SubscribersFilterDetachAndReenableWithoutDuplicates()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            Assert.IsTrue(Application.isPlaying, "The integration fixture must run in Play Mode.");
            var root = new GameObject("channel");
            var a = new GameObject("all"); var b = new GameObject("impact");
            try
            {
                var channel = root.AddComponent<NoiseChannel>();
                var all = a.AddComponent<NoiseListener>(); all.Configure(channel, true, NoiseKind.Other);
                var impact = b.AddComponent<NoiseListener>(); impact.Configure(channel, false, NoiseKind.Impact, .5f);
                channel.Confirm(new NoiseEvent("steps", Vector3.zero, 1, 1, NoiseKind.Footstep));
                channel.Confirm(new NoiseEvent("item", Vector3.zero, 2, .2f, NoiseKind.Impact));
                channel.Confirm(new NoiseEvent("item", Vector3.zero, 3, .8f, NoiseKind.Impact));
                Assert.AreEqual(3, all.Count); Assert.AreEqual(1, impact.Count);
                impact.enabled = false;
                channel.Confirm(new NoiseEvent("item", Vector3.zero, 4, .8f, NoiseKind.Impact));
                Assert.AreEqual(1, impact.Count);
                impact.enabled = true; impact.Configure(channel, false, NoiseKind.Impact, .5f);
                channel.Confirm(new NoiseEvent("item", Vector3.zero, 5, .8f, NoiseKind.Impact));
                Assert.AreEqual(2, impact.Count);
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); Object.DestroyImmediate(root); }
            yield return new ExitPlayMode();
        }
        [UnityTest] public IEnumerator OfflineSourcesShareChannelWithoutFeedbackLoop()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            Assert.IsTrue(Application.isPlaying, "The integration fixture must run in Play Mode.");
            var root = new GameObject("channel"); var source = new GameObject("machine");
            try
            {
                var channel = root.AddComponent<NoiseChannel>(); root.AddComponent<NoiseNetworkRelay>();
                var emitter = source.AddComponent<NoiseEmitter>(); emitter.Configure(channel, NoiseKind.Mechanism);
                int submits = 0, confirms = 0;
                channel.Submitted += _ => submits++;
                channel.Confirmed += noise => { confirms++; Assert.AreEqual(NoiseKind.Mechanism, noise.Kind); };
                Assert.IsTrue(emitter.Emit()); Assert.AreEqual(1, submits); Assert.AreEqual(1, confirms);
            }
            finally { Object.DestroyImmediate(source); Object.DestroyImmediate(root); }
            yield return new ExitPlayMode();
        }
        [Test] public void ChannelsAreIsolated()
        {
            var a = new GameObject("a"); var b = new GameObject("b");
            try
            {
                var ca = a.AddComponent<NoiseChannel>(); var cb = b.AddComponent<NoiseChannel>();
                int count = 0; cb.Confirmed += _ => count++;
                ca.Confirm(new NoiseEvent("source", Vector3.zero, 0, 1));
                Assert.AreEqual(0, count);
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }
    }
}
