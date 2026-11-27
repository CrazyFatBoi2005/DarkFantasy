using System.Collections;
using System.Linq;
using DarkFantasy.Map;
using DarkFantasy.EditorTools;
using DarkFantasy.EventFocus;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class PlayerMapIntegrationTests
    {
        [UnityTearDown]
        public IEnumerator ExitPlayModeAfterFailure()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator OfflineLab_RevealPingOpenDamageAndFloorIsolation()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PlayerMapSetup.Build();
            EditorSceneManager.OpenScene(PlayerMapSetup.ScenePath);
            var before = Object.FindFirstObjectByType<MapSession>();
            Assert.NotNull(before.Definition, "Saved lab reference missing: " + EditorJsonUtility.ToJson(before));
            Assert.NotNull(before.LocalPlayer,"Saved offline player reference missing");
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
            var crate = Object.FindFirstObjectByType<MapPingTarget>();
            Assert.NotNull(crate);
            Vector3 eye = player.position + Vector3.up * .9f;
            Vector3 direction = (crate.transform.position-eye).normalized;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = Vector3.Lerp(eye,crate.transform.position,.5f);
            yield return new WaitForSecondsRealtime(.15f);
            Physics.SyncTransforms();
            session.RequestWorldPing(eye,direction);
            Assert.AreEqual(2,session.Pings.Count);
            var wallPing = session.Pings[1];
            Assert.IsTrue(wallPing.IsWorld);
            Assert.IsFalse(wallPing.IsObject,"A wall must block the crate.");
            Assert.That(Vector3.Distance(eye,wallPing.WorldPoint),Is.LessThan(Vector3.Distance(eye,crate.transform.position)),
                "The wall intercepts the ray before the crate, whichever direction the selected crate lies in.");
            Object.Destroy(wall);
            yield return new WaitForSecondsRealtime(.15f);
            Physics.SyncTransforms();
            session.RequestWorldPing(eye,direction);
            Assert.AreEqual(3,session.Pings.Count);
            Assert.IsTrue(session.Pings[2].IsObject);
            Assert.AreSame(crate.transform,session.Pings[2].Target);
            Assert.NotNull(player.GetComponent<MapPingGesture>(),"A world ping should trigger the gesture.");
            Assert.AreEqual(revision,session.Exploration.Revision,"World pings must not reveal the destination.");
            var pose = player.GetComponent<WatcherMapPose>();
            Assert.NotNull(pose, "The map lab must have the same pose component as the game.");
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<WatcherMapGrip>("Assets/Game/Art/Watcher/Map/FieldMapGrip.asset"), pose.Grip);
            Assert.IsTrue(pose.IsBound, "The map lab must use the Watcher humanoid with both hands.");
            var locks = player.GetComponent<PlayerActionLocks>();
            var humanoid = player.GetComponentsInChildren<Animator>().First(a=>a.isHuman && a.avatar && a.avatar.isValid);
            var rightHand = humanoid.GetBoneTransform(HumanBodyBones.RightHand);
            if (!rightHand.Find("ItemSocket_R"))
                new GameObject("ItemSocket_R").transform.SetParent(rightHand, false);
            var hands = player.GetComponent<ItemHands>() ?? player.gameObject.AddComponent<ItemHands>();
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var renderer = prop.GetComponent<Renderer>();
            var item = prop.AddComponent<HeldItem>();
            hands.ApplyNetworkHeldItem(item, true);
            Assert.AreSame(item, hands.Held);
            Assert.IsFalse(renderer.forceRenderingOff);
            view.Open();
            Assert.IsTrue(view.IsOpen && PlayerMapView.Blocks(view) && locks.IsBlocked);
            Assert.IsFalse(view.IsMapVisible, "The opaque screen would cover the draw gesture.");
            Assert.IsTrue(renderer.forceRenderingOff);
            float timeout = Time.realtimeSinceStartup + 3f;
            while (!view.IsMapVisible && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(view.IsMapVisible, "Reading should become available after the draw gesture.");
            using (locks.Acquire())
            {
                view.Close();
                Assert.IsTrue(locks.IsBlocked, "Closing the map must retain unrelated locks.");
            }
            Assert.IsFalse(view.IsOpen || view.IsMapVisible || PlayerMapView.Blocks(view) || locks.IsBlocked);
            Assert.IsTrue(PlayerMapView.ConsumesEscape(view));
            Assert.IsTrue(pose.Playing, "Stowing should remain visible after inputs are restored.");
            Assert.IsTrue(renderer.forceRenderingOff, "The item should not overlap the map during stow.");
            timeout = Time.realtimeSinceStartup + 3f;
            while (pose.Playing && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsFalse(pose.Playing, "The stow should finish without another input.");
            yield return null;
            Assert.IsFalse(renderer.forceRenderingOff);
            Assert.AreSame(item, hands.Held, "Opening the map must preserve the item in the player's inventory.");

            view.Open();
            view.NotifyDamage();
            Assert.IsFalse(view.IsOpen || pose.Playing || locks.IsBlocked || renderer.forceRenderingOff);
            view.Open();
            view.enabled = false;
            Assert.IsFalse(view.IsOpen || pose.Playing || locks.IsBlocked);
            yield return new ExitPlayMode();
        }
    }
}
