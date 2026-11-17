using System.Collections;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Net;
using DarkFantasy.UI;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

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
            var source = raven.GetComponent<DialogueSource>();
            var delta = Vector3.ProjectOnPlane(source.CenterPosition - player.transform.position, Vector3.up);
            var point = source.CenterPosition - delta.normalized * 1.35f;
            point.y = player.transform.position.y;
            player.GetComponent<NetPlayer>().Teleport(point, Quaternion.LookRotation(delta));
            var menu = Object.FindAnyObjectByType<AdaptiveMainMenu>();
            if (menu) menu.SetSessionMenu(false);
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
    }
}
