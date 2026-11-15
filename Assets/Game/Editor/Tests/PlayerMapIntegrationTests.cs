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
        private bool previousRunInBackground, changedRunInBackground;
        [UnityTearDown]
        public IEnumerator LeavePlayModeAfterFailure()
        {
            if (changedRunInBackground) Application.runInBackground = previousRunInBackground;
            changedRunInBackground = false;
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator OfflineLab_RevealPingOpenDamageAndFloorIsolation()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MapPresentationValidation.Prepare();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EditorSceneManager.OpenScene(MapPresentationValidation.ScenePath);
            var before = Object.FindFirstObjectByType<MapSession>();
            Assert.NotNull(before.Definition, "Saved lab reference missing: " + EditorJsonUtility.ToJson(before));
            Assert.NotNull(before.LocalPlayer, "Saved offline reference missing: " + EditorJsonUtility.ToJson(before));
            yield return new EnterPlayMode();
            previousRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            changedRunInBackground = true;
            yield return null;
            yield return null;
            Assert.IsTrue(DarkFantasy.Voice.VoiceRuntime.Instance == null || !DarkFantasy.Voice.VoiceRuntime.Instance.enabled, "Lab must not start voice services");
            var session = Object.FindFirstObjectByType<MapSession>();
            Assert.NotNull(session);
            Assert.IsTrue(session.Definition != null && session.Definition.IsValid, "Lab definition: " + (session.Definition == null ? "null; " + EditorJsonUtility.ToJson(session) : EditorJsonUtility.ToJson(session.Definition)));
            session.RevealAt(new Vector3(-6,1,-6));
            Assert.NotNull(session.Exploration);
            var player = session.LocalPlayer;
            Assert.NotNull(player, "Offline player missing after Play: spawned=" + session.IsSpawned +
                " listening=" + (Unity.Netcode.NetworkManager.Singleton && Unity.Netcode.NetworkManager.Singleton.IsListening) +
                " session=" + JsonUtility.ToJson(session));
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
            Assert.That(wallPing.WorldPoint.z,Is.LessThan(crate.transform.position.z));
            Object.Destroy(wall);
            yield return new WaitForSecondsRealtime(.15f);
            Physics.SyncTransforms();
            session.RequestWorldPing(eye,direction);
            Assert.AreEqual(3,session.Pings.Count);
            Assert.IsTrue(session.Pings[2].IsObject);
            Assert.AreSame(crate.transform,session.Pings[2].Target);
            Assert.NotNull(player.GetComponent<MapPingGesture>(),"A world ping should trigger the gesture.");
            Assert.AreEqual(revision,session.Exploration.Revision,"World pings must not reveal the destination.");
            var sourceSkins = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var sourceMeshes = new Mesh[sourceSkins.Length];
            int originalTriangles = 0;
            for (int i = 0; i < sourceSkins.Length; i++)
            { sourceMeshes[i] = sourceSkins[i].sharedMesh; originalTriangles += sourceMeshes[i].triangles.Length; }
            var rigidHead = player.GetComponentsInChildren<MeshRenderer>(true);
            var rigidCasting = new UnityEngine.Rendering.ShadowCastingMode[rigidHead.Length];
            var rigidForceOff = new bool[rigidHead.Length];
            for (int i = 0; i < rigidHead.Length; i++)
            { rigidCasting[i] = rigidHead[i].shadowCastingMode; rigidForceOff[i] = rigidHead[i].forceRenderingOff; }
            Assert.That(rigidHead.Length, Is.GreaterThanOrEqualTo(2), "The fixture must include the separate skull and jaw.");
            var lens = player.GetComponentInChildren<Camera>();
            Vector3 originalLensPosition = lens.transform.localPosition;
            Quaternion originalLensRotation = lens.transform.localRotation;
            view.Open(); Assert.IsTrue(view.IsOpen); Assert.IsTrue(PlayerMapView.Blocks(view));
            Assert.IsFalse(view.IsScreenReady, "Plan must wait for unfolding, while logical opening is immediate.");
            var reading = player.GetComponent<MapReadingPresentation>();
            Assert.NotNull(reading); Assert.IsTrue(reading.IsReading);
            // A hidden editor can spend seconds warming the first rendered rig/shader frame.
            // Motion tests verify the 0.65 s sequence separately from this cold-start budget.
            double readingTimeout = Time.realtimeSinceStartupAsDouble + 30;
            while (!view.IsScreenReady && Time.realtimeSinceStartupAsDouble < readingTimeout) yield return null;
            Assert.IsTrue(view.IsScreenReady, "Reading stalled: open=" + view.IsOpen + " requested=" + reading.IsReading +
                " progress=" + reading.Progress + " active=" + reading.isActiveAndEnabled + " sheet=" + reading.HasSheet);
            Assert.IsTrue(reading.HasSheet);
            Animator reader = null;
            foreach (var candidate in player.GetComponentsInChildren<Animator>(true))
                if (candidate.isHuman && candidate.avatar && candidate.avatar.isValid) { reader = candidate; break; }
            Assert.NotNull(reader);
            Vector3 leftWrist = reader.GetBoneTransform(HumanBodyBones.LeftHand).position;
            Vector3 rightWrist = reader.GetBoneTransform(HumanBodyBones.RightHand).position;
            Assert.That(Vector3.Dot(rightWrist - leftWrist, player.right), Is.GreaterThan(.1f),
                "Reading grips must keep the actual left and right wrists on their corresponding sides.");
            int armTriangles = 0;
            foreach (var skin in sourceSkins) armTriangles += skin.sharedMesh.triangles.Length;
            Assert.That(armTriangles, Is.GreaterThan(0).And.LessThan(originalTriangles),
                "The owner's camera must retain real arm geometry while hiding the inside of the head/body.");
            foreach (var rigid in rigidHead)
                Assert.IsTrue(rigid.forceRenderingOff || rigid.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly,
                    "Rigid skull/jaw must not cover the owner's reading view: " + rigid.name);
            // NGO deactivates remote camera objects without changing Camera.enabled.
            lens.gameObject.SetActive(false);
            yield return null;
            yield return null;
            for (int i = 0; i < sourceSkins.Length; i++) Assert.AreSame(sourceMeshes[i], sourceSkins[i].sharedMesh,
                "An inactive camera must retain the observer's full skeleton, even with enabled=true.");
            for (int i = 0; i < rigidHead.Length; i++) Assert.AreEqual(rigidCasting[i], rigidHead[i].shadowCastingMode);
            lens.gameObject.SetActive(true);
            yield return null;
            yield return null;
            MapPingGesture.Play(player, player.position + Vector3.forward * 3f);
            yield return null;
            Assert.IsTrue(view.IsOpen, "A delayed older ping echo must not close the newly opened map.");
            Assert.IsFalse(player.GetComponent<MapPingGesture>().ControlsArmPose);
            Assert.That(reading.MaximumGripError, Is.LessThan(.03f), "Both actual wrists must reach the unfolded sheet.");
            Assert.That(Quaternion.Angle(originalLensRotation, lens.transform.localRotation), Is.LessThan(.001f), "Reading must not rotate the gameplay view.");

            view.NotifyDamage(); Assert.IsFalse(view.IsOpen); Assert.IsFalse(PlayerMapView.Blocks(view));
            Assert.IsFalse(reading.IsReading); Assert.AreEqual(0f, reading.Progress);
            for (int i = 0; i < sourceSkins.Length; i++) Assert.AreSame(sourceMeshes[i], sourceSkins[i].sharedMesh,
                "The original full-body mesh must return immediately on interruption.");
            for (int i = 0; i < rigidHead.Length; i++)
            {
                Assert.AreEqual(rigidCasting[i], rigidHead[i].shadowCastingMode, "Rigid head shadows must be restored.");
                Assert.AreEqual(rigidForceOff[i], rigidHead[i].forceRenderingOff, "Rigid head visibility must be restored.");
            }
            Assert.That(Vector3.Distance(originalLensPosition, lens.transform.localPosition), Is.LessThan(.0001f), "Damage must restore camera framing immediately.");
            view.Open(); yield return null; view.Close();
            Assert.IsFalse(PlayerMapView.Blocks(view)); Assert.IsFalse(view.IsScreenReady);
            MapPingGesture.Play(player, player.position + Vector3.forward * 3f + Vector3.up);
            yield return null;
            Assert.AreEqual(0f, reading.Progress, "A new pointing gesture must interrupt decorative map folding.");
            view.Open(); Assert.IsTrue(reading.IsReading);
            view.NotifyDamage(); Assert.AreEqual(0f, reading.Progress);
            var hands = player.gameObject.AddComponent<DarkFantasy.Items.ItemHands>(); hands.enabled = false;
            var item = new GameObject("Held map-swap fixture").AddComponent<DarkFantasy.Items.HeldItem>();
            var visible = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            visible.transform.SetParent(item.transform, false);
            var alreadyHidden = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
            alreadyHidden.transform.SetParent(item.transform, false); alreadyHidden.forceRenderingOff = true;
            var light = item.gameObject.AddComponent<Light>(); light.enabled = true;
            typeof(DarkFantasy.Items.ItemHands).GetField("held", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(hands, item);
            var movement = player.GetComponent<FirstPersonController>(); movement.enabled = false;
            view.Open(); Assert.IsTrue(visible.forceRenderingOff); Assert.IsTrue(light.enabled);
            view.NotifyDamage();
            Assert.IsFalse(visible.forceRenderingOff); Assert.IsTrue(alreadyHidden.forceRenderingOff);
            Assert.AreSame(item, hands.Held); Assert.IsTrue(light.enabled);
            Assert.IsFalse(movement.enabled, "Closing the map must not release another movement restriction.");
            view.Open(); view.enabled = false; Assert.IsFalse(view.IsOpen);
            yield return new ExitPlayMode();
        }
    }
}
