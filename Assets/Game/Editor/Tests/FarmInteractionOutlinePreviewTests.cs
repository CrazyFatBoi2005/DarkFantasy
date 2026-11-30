using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.UI;
using DarkFantasy.Rendering;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmInteractionOutlinePreviewTests
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private static readonly (InteractionOutlineStyle style, InteractionOutlineLook look, float age, string name)[] Styles =
        {
            (InteractionOutlineStyle.Inner, InteractionOutlineLook.Bone, 1f, "bone"),
            (InteractionOutlineStyle.Inner, InteractionOutlineLook.Ember, 1f, "ember"),
            (InteractionOutlineStyle.Inner, InteractionOutlineLook.Frost, .31f, "frost"),
            (InteractionOutlineStyle.Inner, InteractionOutlineLook.Silver, .11f, "silver"),
            (InteractionOutlineStyle.Double, InteractionOutlineLook.Bone, 1f, "double")
        };

        [Test]
        public void SignedPropMakesSilhouetteFromTheBodyOnly()
        {
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var sign = new GameObject("Printed sign");
                sign.transform.SetParent(prop.transform);
                var text = sign.AddComponent<TextMeshPro>();
                var canMask = typeof(InteractionOutlinePass).GetMethod("CanMask", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(canMask.Invoke(null, new object[] { prop.GetComponent<MeshRenderer>() }), Is.True);
                Assert.That(canMask.Invoke(null, new object[] { text.GetComponent<MeshRenderer>() }), Is.False);
                using var pass = new InteractionOutlinePass();
                Assert.That(pass.renderPassEvent,
                    Is.EqualTo(UnityEngine.Rendering.Universal.RenderPassEvent.BeforeRenderingTransparents));
            }
            finally { Object.DestroyImmediate(prop); }
        }

        [UnityTest]
        public IEnumerator CompareInteractionHighlightsInFarmGameView()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("The farm comparison needs a graphics device.");

            var previousScene = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(ScenePath);
            yield return new EnterPlayMode();

            bool oldCursor = GameplayCursor.SimulateLocked;
            float oldTimeScale = Time.timeScale;
            var output = Environment.GetEnvironmentVariable("DF_OUTLINE_PREVIEW");
            if (!string.IsNullOrEmpty(output)) Directory.CreateDirectory(output);
            try
            {
                var bootstrap = Object.FindAnyObjectByType<FarmSheepPlaytest>();
                Assert.That(bootstrap && bootstrap.Launch(true, true), Is.True);
                NetworkObject player = null;
                var round = Object.FindAnyObjectByType<FarmSheepRound>();
                yield return WaitFor(() => (player = NetworkManager.Singleton.LocalClient?.PlayerObject) && round.IsSpawned,
                    "Solo player in the farm");

                Object.FindAnyObjectByType<AdaptiveMainMenu>()?.SetSessionMenu(false);
                GameplayCursor.SimulateLocked = true;
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                ((NetworkVariable<byte>)typeof(FarmSheepRound).GetField("stage", flags).GetValue(round)).Value = 3;
                var sheep = round.Animals.First(animal => !animal.IsAnomalous);
                var mover = player.GetComponent<PlayerBodyMover>();
                var camera = player.GetComponent<EventFocusPlayer>().View;
                player.GetComponent<ConveyorAimHighlight>().enabled = false;
                var hands = player.GetComponent<ItemHands>();
                var ground = (Collider)typeof(FarmSheepRound).GetField("ground", flags).GetValue(round);
                var tiePosts = (BoxCollider[])typeof(FarmSheepRound).GetField("healthyTiePosts", flags).GetValue(round);

                Vector3 Feet(float x, float z)
                {
                    Assert.That(ground.Raycast(new Ray(new Vector3(x, 30f, z), Vector3.down), out var hit, 60f), Is.True);
                    return hit.point + Vector3.up * .04f;
                }

                IEnumerator LookAt(Vector3 point, int frames = 10)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        mover.SetEventFocusLook(Quaternion.LookRotation(point - camera.transform.position));
                        yield return null;
                    }
                }

                var sheepPose = Quaternion.Euler(0f, 142f, 0f);
                var sheepPosition = Feet(-22.9f, 76.8f);
                player.GetComponent<NetPlayer>().Teleport(Feet(-22.53f, 77.94f), Quaternion.identity);
                yield return WaitFor(() => hands.Held && hands.Held.GetComponent<NetworkArtifactCarry>(),
                    "Player has the farm ring lantern");
                var lantern = hands.Held.GetComponent<NetworkArtifactCarry>();
                // Keep time running very slowly so the world camera renders a stable comparison.
                for (int frame = 0; frame < 12; frame++) yield return null;
                Time.timeScale = .0001f;
                sheep.GetComponent<NetworkTransform>().Teleport(sheepPosition, sheepPose, sheep.transform.localScale);
                int moved = 0;
                foreach (var neighbor in round.Animals)
                {
                    if (neighbor == sheep) continue;
                    if ((neighbor.transform.position - sheepPosition).sqrMagnitude > 9f) continue;
                    var clearSpot = Feet(-26f, 74.3f - moved++ * .75f);
                    neighbor.GetComponent<NetworkTransform>().Teleport(clearSpot, neighbor.transform.rotation, neighbor.transform.localScale);
                }
                foreach (var animator in sheep.GetComponentsInChildren<Animator>()) animator.speed = 0f;
                Physics.SyncTransforms();

                yield return LookAt(sheepPosition + Vector3.up * .9f);
                yield return Compare(camera, sheep.transform, output, "sheep");

                var post = tiePosts.OrderBy(item =>
                    (item.bounds.center - new Vector3(-23.15f, -5.4f, 89f)).sqrMagnitude).First();
                var top = post.bounds.center;
                top.y = post.bounds.max.y;
                Assert.That(lantern.ServerPlace(top + Vector3.up * .01f, Quaternion.Euler(0f, 18f, 0f)), Is.True);
                lantern.GetComponent<Rigidbody>().isKinematic = true;
                Physics.SyncTransforms();

                var lookFrom = top + Vector3.back * .76f + Vector3.right * .18f;
                player.GetComponent<NetPlayer>().Teleport(Feet(lookFrom.x, lookFrom.z), Quaternion.identity);
                yield return LookAt(top + Vector3.up * .22f);
                yield return Compare(camera, lantern.transform, output, "lantern");

                lookFrom = top + Vector3.back * 1.48f + Vector3.right * .52f;
                player.GetComponent<NetPlayer>().Teleport(Feet(lookFrom.x, lookFrom.z), Quaternion.identity);
                yield return LookAt(post.bounds.center + Vector3.up * .12f);
                yield return Compare(camera, post.transform, output, "post");
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                GameplayCursor.SimulateLocked = oldCursor;
                if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
            }

            yield return new ExitPlayMode();
            if (previousScene.Any(scene => scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previousScene);
        }

        private static IEnumerator Compare(Camera camera, Transform target, string output, string subject)
        {
            using var outline = new InteractionOutlinePass();
            foreach (var (style, look, age, name) in Styles)
            {
                int previousCount = outline.RenderedFrames;
                outline.Show(camera, target, style, look, age);
                yield return WaitFor(() => outline.RenderedFrames > previousCount, $"Unity rendered {subject} {name}");
                yield return Capture(output, subject + "-" + name);
            }
        }

        private static IEnumerator Capture(string output, string frame)
        {
            if (string.IsNullOrEmpty(output)) yield break;
            string file = Path.Combine(output, frame + ".png");
            File.Delete(file);
            ScreenCapture.CaptureScreenshot(file);
            yield return WaitFor(() => File.Exists(file) && new FileInfo(file).Length > 1024, "Game View capture " + frame);
        }

        private static IEnumerator WaitFor(Func<bool> check, string description)
        {
            var deadline = Time.realtimeSinceStartup + 12f;
            while (!check() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(check(), Is.True, description);
        }

    }
}
