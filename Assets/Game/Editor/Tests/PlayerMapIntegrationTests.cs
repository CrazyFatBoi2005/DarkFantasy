using System.Collections;
using DarkFantasy.Map;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class PlayerMapIntegrationTests
    {
        [UnityTest]
        public IEnumerator OfflineLab_RevealPingOpenDamageAndFloorIsolation()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PlayerMapSetup.Build();
            EditorSceneManager.OpenScene(PlayerMapSetup.ScenePath);
            var before = Object.FindFirstObjectByType<MapSession>();
            Assert.NotNull(before.Definition, "Saved lab reference missing: " + EditorJsonUtility.ToJson(before));
            yield return new EnterPlayMode();
            yield return null;
            yield return null;
            Assert.IsTrue(DarkFantasy.Voice.VoiceRuntime.Instance == null || !DarkFantasy.Voice.VoiceRuntime.Instance.enabled, "Lab must not start voice services");
            var session = Object.FindFirstObjectByType<MapSession>();
            Assert.NotNull(session);
            Assert.IsTrue(session.Definition != null && session.Definition.IsValid, "Lab definition: " + (session.Definition == null ? "null; " + EditorJsonUtility.ToJson(session) : EditorJsonUtility.ToJson(session.Definition)));
            session.RevealAt(new Vector3(-6,1,-6));
            Assert.NotNull(session.Exploration);
            var player = session.LocalPlayer;
            Assert.NotNull(player);
            var view = player.GetComponent<PlayerMapView>();
            Assert.NotNull(view);
            session.RevealAt(player.position);
            Assert.IsTrue(session.Exploration.IsRevealed(0,new Vector2(player.position.x,player.position.z)));
            int revision = session.Exploration.Revision;
            Assert.IsTrue(session.RequestPing(1,new Vector2(12,12)));
            Assert.AreEqual(1,session.Pings.Count);
            Assert.AreEqual(revision,session.Exploration.Revision,"Pings must not reveal the destination.");
            Assert.IsFalse(session.RequestPing(99,Vector2.zero));
            Assert.IsFalse(session.RequestPing(0,new Vector2(float.NaN,0)));
            view.Open(); Assert.IsTrue(view.IsOpen); Assert.IsTrue(PlayerMapView.Blocks(view));
            view.NotifyDamage(); Assert.IsFalse(view.IsOpen); Assert.IsFalse(PlayerMapView.Blocks(view));
            view.Open(); view.enabled = false; Assert.IsFalse(view.IsOpen);
            yield return new ExitPlayMode();
        }
    }
}
