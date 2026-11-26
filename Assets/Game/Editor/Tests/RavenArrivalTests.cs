using System.Collections;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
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
        public void ArrivalGreetingHasThreeDistinctLinesWithTheSameChoices()
        {
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/Data/FarmRavenArrival.json");
            var graph = DialogueGraph.Parse(data.text);
            var greeting = graph.Find("hello");
            Assert.That(greeting.TextVariantCount, Is.EqualTo(3));
            Assert.That(Enumerable.Range(0, greeting.TextVariantCount).Select(greeting.TextVariant).Distinct().Count(),
                Is.EqualTo(3));
            CollectionAssert.AreEquivalent(new[] { "road", "name" }, greeting.Choices.Select(choice => choice.Next));
            Assert.That(graph.Find("road").TextVariantCount, Is.EqualTo(1));
        }

        [Test]
        public void FarmHasOnePerchedRavenWithOptionalTalkInFrontOfSpawn()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var look = roots.SelectMany(r => r.GetComponentsInChildren<RavenArrivalLook>(true)).Single();
                var source = look.GetComponent<DialogueSource>();
                Assert.That(source.SourceId, Is.EqualTo(RavenArrivalLook.SourceId));
                Assert.That(source.Graph.Mode, Is.EqualTo(DialogueMode.Solo));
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
        public IEnumerator FarmHostCanStartOptionalRavenDialogue()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("The farm Play Mode camera requires a graphics device.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            yield return new EnterPlayMode();
            var bootstrap = Object.FindAnyObjectByType<FarmSheepPlaytest>();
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
            yield return VerifyEyesOnThePlayerCamera(raven);
            yield return VerifyStationaryGazeCadence(raven);
            var source = raven.GetComponent<DialogueSource>();
            var delta = Vector3.ProjectOnPlane(source.CenterPosition - player.transform.position, Vector3.up);
            var point = source.CenterPosition - delta.normalized * 1.35f;
            point.y = player.transform.position.y;
            player.GetComponent<NetPlayer>().Teleport(point, Quaternion.LookRotation(delta));
            yield return null;
            yield return null;
            Assert.That(Vector3.Distance(player.transform.position, source.CenterPosition), Is.LessThan(source.InteractRadius));
            Assert.That(director.ActiveSoloCount, Is.Zero, "The meeting must wait for player input.");
            Assert.That(source.RequestStart(), Is.True, "The local host must be able to send the interaction request.");
            end = Time.realtimeSinceStartup + 4f;
            while (director.ActiveSoloCount == 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(director.TryGetSoloParticipant(RavenArrivalLook.SourceId, out ulong client), Is.True);
            Assert.That(client, Is.EqualTo(player.OwnerClientId));
            yield return new ExitPlayMode();
            if (previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previous);
        }

        static IEnumerator VerifyStationaryGazeCadence(RavenArrivalLook raven)
        {
            var head = raven.transform.Find("Raven_V19").GetComponentsInChildren<Transform>()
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
            var head = raven.transform.Find("Raven_V19").GetComponentsInChildren<Transform>()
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
