using System.Collections;
using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class EventFocusGameplayTests
    {
        private static void Capture(Camera camera, string path)
        {
            var texture = new RenderTexture(960, 540, 24);
            var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                texture.Create();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture;
                pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); pixels.Apply();
                System.IO.File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; texture.Release();
                Object.Destroy(texture); Object.Destroy(pixels);
            }
        }

        private static IEnumerator AdvanceGameplay(float seconds)
        {
            // Wall-clock waits can expire during shader compilation before any LateUpdate ran.
            // Count actual player frames, with the same hitch cap as the mover under test.
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            int previousFrame = Time.frameCount;
            float elapsed = 0;
            while (elapsed < seconds)
            {
                yield return null;
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline),
                    "The player loop did not advance within the test safety timeout.");
                if (Time.frameCount == previousFrame) continue;
                previousFrame = Time.frameCount;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            }
            // The test coroutine resumes before LateUpdate; observe the completed last frame.
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator Lab_BrakesPreservesCarryAndResumesLook()
        {
            // Imports and earlier tests can queue a PlayerSettings assembly reload. Drain it
            // at a test-runner reload boundary before loading the gameplay fixture.
            yield return new RecompileScripts(false);
            DarkFantasy.EditorTools.EventFocusLabSetup.Build();
            EditorSceneManager.OpenScene(DarkFantasy.EditorTools.EventFocusLabSetup.ScenePath);
            Assert.That(Object.FindAnyObjectByType<EventFocusPlayer>(), Is.Not.Null,
                "The focus laboratory must contain its player before entering Play Mode.");
            yield return new EnterPlayMode();
            yield return null;
            Assert.That(Application.isPlaying, Is.True,
                "Play Mode did not start after the edit-mode compilation barrier.");
            Assert.That(UnityEngine.SceneManagement.SceneManager.GetSceneByPath(
                DarkFantasy.EditorTools.EventFocusLabSetup.ScenePath).isLoaded, Is.True,
                "The focus laboratory was replaced during the Play Mode transition.");
            var focus = Object.FindFirstObjectByType<EventFocusPlayer>();
            Assert.That(focus, Is.Not.Null);
            var mover = focus.GetComponent<PlayerZombieMover>();
            Assert.That(mover.isActiveAndEnabled, Is.True);
            var hands = focus.GetComponent<ItemHands>();
            Assert.That(hands, Is.Not.Null);
            var itemObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            itemObject.name = "Focus carry test payload"; itemObject.transform.localScale = Vector3.one * .15f;
            itemObject.AddComponent<Rigidbody>();
            var item = itemObject.AddComponent<HeldItem>();
            typeof(ItemHands).GetMethod("Adopt", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hands, new object[] { item });
            Assert.That(hands.Held, Is.SameAs(item));
            mover.Autopilot = true; mover.AutoMove = Vector2.up;
            yield return AdvanceGameplay(.4f);
            var target = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            target.name = "Runtime focus target"; target.transform.localScale = Vector3.one * .35f;
            target.transform.position = focus.View.transform.position + Vector3.right * 5;
            Assert.That(focus.Begin("runtime", target.transform, default, 540f, 60f), Is.True);
            yield return AdvanceGameplay(.8f);
            Assert.That(new Vector2(mover.WorldVelocity.x, mover.WorldVelocity.z).magnitude, Is.LessThan(.05f));
            Assert.That(hands.Held, Is.SameAs(item)); Assert.That(item.IsHeld, Is.True);
            Assert.That(hands.Throw(), Is.False); Assert.That(hands.Place(), Is.False);
            Assert.That(focus.IsFocusing, Is.True, "The real-time safety timeout must not expire during first-frame shader compilation.");
            Assert.That(Vector3.Angle(focus.View.transform.forward, target.transform.position - focus.View.transform.position), Is.LessThan(1f));
            string captureFolder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../output/event-focus"));
            System.IO.Directory.CreateDirectory(captureFolder);
            Capture(focus.View, System.IO.Path.Combine(captureFolder, "focused.png"));
            var heldRotation = focus.View.transform.rotation;
            mover.AutoMove = Vector2.zero; mover.Autopilot = false;
            focus.Complete("runtime");
            yield return null; yield return null;
            Assert.That(Quaternion.Angle(heldRotation, focus.View.transform.rotation), Is.LessThan(2f));
            Assert.That(PlayerActionLocks.Blocks(mover), Is.False);
            Assert.That(hands.Held, Is.SameAs(item));
            Object.Destroy(target); Object.Destroy(itemObject);
            yield return new ExitPlayMode();
        }
    }
}
