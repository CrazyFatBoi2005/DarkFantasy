using System.Collections;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using DarkFantasy.EventFocus;
using DarkFantasy.Net;
using DarkFantasy.Rendering;
using DarkFantasy.UI;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTests
{
    public sealed class RavenArrivalTests
    {
        [Test]
        public void TiltDoesNotChangeWhereTheHeadLooks()
        {
            var direction = new Vector3(.4f, .2f, 1).normalized;
            var left = RavenArrivalLook.Rotation(RavenArrivalLook.Angles(direction, -25));
            var right = RavenArrivalLook.Rotation(RavenArrivalLook.Angles(direction, 25));
            Assert.That(Vector3.Angle(left * Vector3.forward, direction), Is.LessThan(.1f));
            Assert.That(Vector3.Angle(right * Vector3.forward, direction), Is.LessThan(.1f));
            Assert.That(Quaternion.Angle(left, right), Is.EqualTo(50).Within(.1f));
        }

        [Test]
        public void RavenCanTrackAPlayerBehindThePerch()
        {
            var direction = new Vector3(-.1f, .2f, -1).normalized;
            var rotation = RavenArrivalLook.Rotation(RavenArrivalLook.Angles(direction, 18));
            Assert.That(Vector3.Angle(rotation * Vector3.forward, direction), Is.LessThan(.1f));
        }

        [Test]
        public void ArrivalScriptHasTheApprovedNineLinesAndOneHouseCue()
        {
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Data/FarmRavenArrival.json");
            var script = Newtonsoft.Json.Linq.JObject.Parse(data.text);
            var lines = (Newtonsoft.Json.Linq.JArray)script["lines"];
            Assert.That(lines.Count, Is.EqualTo(9));
            Assert.That((string)lines[3]["text"], Is.EqualTo("That's Frank's house."));
            Assert.That((string)lines[4]["text"], Is.EqualTo("The Master needs a sheep with human eyes."));
            CollectionAssert.AreEqual(new[] { 3 }, Enumerable.Range(0, lines.Count)
                .Where(i => (bool?)lines[i]["lookAtHouse"] == true));
        }

        [Test]
        public void FarmUsesOnePerchedRavenAndAnAuthoredHouseFocus()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var look = roots.SelectMany(r => r.GetComponentsInChildren<RavenArrivalLook>(true)).Single();
                Assert.That(look.GetComponent<DialogueSource>(), Is.Null);
                var intro = new SerializedObject(look);
                Assert.That(intro.FindProperty("arrivalDialogue").objectReferenceValue, Is.Not.Null);
                Assert.That(intro.FindProperty("arrivalHouseTarget").objectReferenceValue, Is.Not.Null);
                Assert.That(intro.FindProperty("arrivalHouseView").objectReferenceValue, Is.Not.Null);
                var spawn = roots.SelectMany(r => r.GetComponentsInChildren<FarmSheepPlaytest>(true)).Single();
                var preview = (GameObject)new SerializedObject(spawn).FindProperty("preview").objectReferenceValue;
                var local = preview.transform.InverseTransformPoint(look.transform.position);
                Assert.That(local.z, Is.GreaterThan(1.8f).And.LessThan(3.5f));
                var raven = look.transform.Find("Raven_V19");
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(raven.gameObject), Is.EqualTo("Assets/Game/Prefabs/Raven_V19.prefab"));
                Assert.That(raven.GetComponentInChildren<ParticleSystem>().main.loop, Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [Test]
        public void AuraLeavesClearanceAroundThePerchedRavenThroughAFullHeadTurn()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            var baked = new Mesh();
            try
            {
                var look = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RavenArrivalLook>(true)).Single();
                var model = look.transform.Find("Raven_V19");
                var animation = model.GetComponentInChildren<Animation>();
                var body = model.GetComponentInChildren<SkinnedMeshRenderer>();
                var head = model.GetComponentsInChildren<Transform>().Single(t => t.name == "Head_Swivel");
                var headVertices = head.GetComponent<MeshFilter>().sharedMesh.vertices;
                var (center, radius) = RavenAuraFeature.GetEnvelope(model, head);
                float farthest = 0;
                int frames = Mathf.CeilToInt(animation.clip.length * 8);
                for (int frame = 0; frame < frames; frame++)
                {
                    animation.clip.SampleAnimation(animation.gameObject, frame / 8f);
                    body.BakeMesh(baked);
                    foreach (var vertex in baked.vertices)
                        farthest = Mathf.Max(farthest, (body.transform.TransformPoint(vertex) - center).magnitude);
                    head.parent.localRotation = Quaternion.identity;
                    for (int yaw = 0; yaw < 360; yaw += 30)
                        foreach (float pitch in new[] { -43f, 0f, 43f })
                            foreach (float roll in new[] { -25f, 25f })
                            {
                                head.localRotation = RavenArrivalLook.Rotation(new Vector3(pitch, yaw, roll));
                                foreach (var vertex in headVertices)
                                    farthest = Mathf.Max(farthest, (head.TransformPoint(vertex) - center).magnitude);
                            }
                }
                Assert.That(farthest, Is.LessThan(radius - .045f),
                    "Black rim and cracks need breathing room beyond the entire perched silhouette.");
            }
            finally
            {
                Object.DestroyImmediate(baked);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [UnityTest]
        public IEnumerator FarmIntroStartsAutomaticallyAndReturnsFromHouseToRaven()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("The farm Play Mode camera requires a graphics device.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            var bootstrap = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.Launch(true, true), Is.True);
            NetworkObject player = null;
            RavenArrivalLook raven = null;
            DialogueDirector director = null;
            float end = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < end)
            {
                player = NetworkManager.Singleton?.LocalClient?.PlayerObject;
                raven = Object.FindAnyObjectByType<RavenArrivalLook>();
                director = DialogueDirector.Instance;
                if (player && raven && raven.IsSpawned && director && director.IsSpawned) break;
                yield return null;
            }
            Assert.That(player && raven && raven.IsSpawned && director && director.IsSpawned, Is.True,
                "Farm must spawn the player, raven and dialogue director.");
            var menu = Object.FindAnyObjectByType<AdaptiveMainMenu>();
            if (menu) menu.SetSessionMenu(false);
            var focus = player.GetComponent<EventFocusPlayer>();
            var house = (Transform)new SerializedObject(raven).FindProperty("arrivalHouseTarget").objectReferenceValue;
            var head = (Transform)new SerializedObject(raven).FindProperty("swivel").objectReferenceValue;
            Assert.That(focus && house && head, Is.True);
            var model = raven.transform.Find("Raven_V19");
            var transition = raven.transform.Find("Raven portal transition");
            Assert.That(model && transition, Is.True);
            Assert.That(model.gameObject.activeSelf, Is.False, "The perch starts empty.");
            CapturePortalFrame(focus, "01-empty-perch");
            yield return VerifyPortalTransition(focus, model, transition, departing: false);
            yield return WaitForLine("Well, here we are.");
            Assert.That(focus.IsFocusing && PlayerActionLocks.Blocks(player), Is.True);
            yield return VerifyEyesOnThePlayerCamera(raven);
            yield return WaitForLine("That's Frank's house.");
            yield return CheckView(focus, house);
            yield return WaitForLine("The Master needs a sheep with human eyes.");
            yield return CheckView(focus, head);
            yield return WaitForLine("I'll be watching.");
            yield return WaitForLine(null);
            yield return VerifyPortalTransition(focus, model, transition, departing: true);
            Assert.That(focus.IsFocusing || PlayerActionLocks.Blocks(player), Is.False);
            Assert.That(director.ActiveSoloCount, Is.Zero);
            yield return VerifyStationaryGazeCadence(raven);
            yield return new ExitPlayMode();
            if (previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previous);
        }

        static IEnumerator VerifyPortalTransition(EventFocusPlayer focus, Transform model, Transform transition, bool departing)
        {
            var smoke = transition.Find("Smoke and sparks").GetComponent<MeshRenderer>();
            var feathers = transition.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer != smoke).ToArray();
            Assert.That(feathers, Has.Length.EqualTo(3));
            Assert.That(smoke.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(feathers.All(feather => feather.sharedMaterial.renderQueue < smoke.sharedMaterial.renderQueue), Is.True,
                "The smoke should be drawn after all three feathers.");
            float deadline = Time.realtimeSinceStartup + 7f;
            while ((!smoke.gameObject.activeInHierarchy || model.gameObject.activeSelf == departing) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(smoke.gameObject.activeInHierarchy && model.gameObject.activeSelf != departing, Is.True);
            yield return null; // Capture the camera frame rendered after the model and the cloud changed.
            CapturePortalFrame(focus, departing ? "03-disappearance" : "02-appearance");

            deadline = Time.realtimeSinceStartup + .45f;
            while (!feathers.All(feather => feather.gameObject.activeInHierarchy) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(feathers.All(feather => feather.gameObject.activeInHierarchy), Is.True);
            if (!departing) yield break;

            deadline = Time.realtimeSinceStartup + 1.2f;
            while (smoke.gameObject.activeInHierarchy && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(smoke.gameObject.activeInHierarchy, Is.False);
            Assert.That(feathers.All(feather => feather.gameObject.activeInHierarchy), Is.True,
                "The feather tail must survive the cloud and the disappearing model.");
            yield return null;
            CapturePortalFrame(focus, "04-three-falling-feathers");
        }

        static void CapturePortalFrame(EventFocusPlayer focus, string name)
        {
            var world = focus.View.GetComponent<ReadablePixelCanvas>();
            if (world && world.WorldTarget)
                CaptureWorld(world.WorldTarget, name);
        }

        static IEnumerator WaitForLine(string expected)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (DialogueSpeech.ActiveSubtitleText != expected && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(DialogueSpeech.ActiveSubtitleText, Is.EqualTo(expected));
        }

        static IEnumerator CheckView(EventFocusPlayer focus, Transform target)
        {
            float Error() => Vector3.Angle(focus.View.transform.forward, target.position - focus.View.transform.position);
            float deadline = Time.realtimeSinceStartup + 1.7f;
            while (Error() > 4f && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Error(), Is.LessThanOrEqualTo(4f), "The actual player view should finish turning to the requested subject.");
            yield return null;
            var world = focus.View.GetComponent<ReadablePixelCanvas>();
            if (world && world.WorldTarget)
                CaptureWorld(world.WorldTarget, target.name.StartsWith("Arrival focus") ? "intro-house" : "intro-raven");
        }

        static IEnumerator VerifyStationaryGazeCadence(RavenArrivalLook raven)
        {
            var head = raven.transform.Find("Raven_V19").GetComponentsInChildren<Transform>(true)
                .Single(t => t.name == "Head_Swivel");
            var pose = head.localRotation;
            double firstChange = -1, secondChange = -1;
            double deadline = Time.unscaledTimeAsDouble + 9;
            while (Time.unscaledTimeAsDouble < deadline)
            {
                yield return null;
                if (Quaternion.Angle(pose, head.localRotation) <= .05f)
                    continue;
                pose = head.localRotation;
                if (firstChange < 0)
                {
                    firstChange = Time.unscaledTimeAsDouble;
                    continue;
                }
                secondChange = Time.unscaledTimeAsDouble;
                break;
            }
            Assert.That(secondChange, Is.GreaterThan(firstChange), "The raven must still vary its head pose.");
            Assert.That(secondChange - firstChange, Is.InRange(1.875, 4.25),
                "A stationary player must see a held pose, with tolerance for editor frame timing.");
        }

        static IEnumerator VerifyEyesOnThePlayerCamera(RavenArrivalLook raven)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(
                "Assets/Game/Rendering/Readable/Readable_Renderer.asset");
            var aura = renderer.rendererFeatures.OfType<RavenAuraFeature>().Single();
            Assert.That(aura.isActive, Is.True);
            ReadablePixelCanvas world = null;
            float deadline = Time.realtimeSinceStartup + 4f;
            while (!world && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                world = Object.FindObjectsByType<ReadablePixelCanvas>()
                    .FirstOrDefault(c => c.isActiveAndEnabled && c.WorldTarget);
            }
            Assert.That(world, Is.Not.Null, "The farm player camera must have a readable world target.");
            Color32[] before;
            try
            {
                aura.SetActive(false);
                yield return null;
                yield return null;
                before = CaptureWorld(world.WorldTarget, "before");
            }
            finally { aura.SetActive(true); }
            yield return null;
            yield return null;
            var target = world.WorldTarget;
            var after = CaptureWorld(target, "after");
            var head = raven.transform.Find("Raven_V19").GetComponentsInChildren<Transform>(true)
                .Single(t => t.name == "Head_Swivel");
            var camera = world.GetComponent<Camera>();
            var eye = camera.WorldToViewportPoint(head.TransformPoint(new Vector3(0, .12f, .14f)));
            Assert.That(eye.z, Is.Positive, "The player camera should face the perched raven.");
            var eyePixel = new Vector2(eye.x * target.width, eye.y * target.height);
            int inversions = 0, redEyePixels = 0;
            for (int index = 0; index < after.Length; index++)
            {
                var a = before[index];
                var b = after[index];
                if (Mathf.Abs(a.r + b.r - 255) + Mathf.Abs(a.g + b.g - 255) + Mathf.Abs(a.b + b.b - 255) < 35
                    && Mathf.Abs(a.r - b.r) > 25)
                    inversions++;

                var pixel = new Vector2(index % target.width, index / target.width);
                if ((pixel - eyePixel).sqrMagnitude < 14 * 14
                    && b.r - a.r > 35 && b.r - b.g > 40 && b.r - b.b > 40)
                    redEyePixels++;
            }
            Assert.That(inversions, Is.LessThan(30),
                "The arrival effect should leave the background outside the raven unchanged.");
            Assert.That(redEyePixels, Is.GreaterThan(1),
                "The live player camera should still show red eye magic near the raven's head.");
        }

        static Color32[] CaptureWorld(RenderTexture target, string suffix)
        {
            var previous = RenderTexture.active;
            var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                frame.Apply();
                var colors = frame.GetPixels32();
                // The float world target supplies linear pixels; the comparison and PNG are in display sRGB.
                if (!target.sRGB && QualitySettings.activeColorSpace == ColorSpace.Linear)
                    for (int i = 0; i < colors.Length; i++)
                        colors[i] = ((Color)colors[i]).gamma;
                string folder = System.Environment.GetEnvironmentVariable("DF_RAVEN_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(folder))
                {
                    frame.SetPixels32(colors);
                    frame.Apply();
                    System.IO.Directory.CreateDirectory(folder);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, suffix + ".png"), frame.EncodeToPNG());
                }
                return colors;
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(frame);
            }
        }
    }
}
