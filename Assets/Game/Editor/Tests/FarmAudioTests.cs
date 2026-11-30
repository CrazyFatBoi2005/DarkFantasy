using System.Collections;
using System.Reflection;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.UI;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmAudioTests
    {
        [TestCase("packed dirt", "Dirt", 5)]
        [TestCase("pasture grass", "Grass", 6)]
        [TestCase("shale gravel", "Gravel", 5)]
        [TestCase("oak plank", "Wood", 5)]
        [TestCase("stair tread", "Stairs", 5)]
        [TestCase("cobblestone floor", "Stone", 4)]
        [TestCase("iron grate", "Metal", 5)]
        [TestCase("concrete", "Concrete", 5)]
        public void FootstepsResolveToAuthoredBanks(string material, string bank, int count)
        {
            Assert.That(FarmPlayerFootsteps.Classify(material), Is.EqualTo(bank));
            var clips = Resources.LoadAll<AudioClip>("FarmAudio/Steps/" + bank);
            Assert.That(clips, Has.Length.EqualTo(count));
            foreach (var clip in clips) Assert.That(clip.samples, Is.GreaterThan(0), clip.name);
        }

        [Test]
        public void EverySelectedCueAndSheepVoiceIsImported()
        {
            foreach (var name in new[] { "Coast", "Portal", "PorchDoor", "Tie", "RopeRelease", "Gate", "Bunker", "Bell",
                "Dock", "Stamp", "Latch", "FrankStone", "Return", "Ritual", "HorseMud",
                "Animals/Voice/1", "Animals/Voice/2", "Animals/Voice/3" })
            {
                var clip = Resources.Load<AudioClip>("FarmAudio/" + name);
                Assert.That(clip, Is.Not.Null, name);
                Assert.That(clip.samples, Is.GreaterThan(0), name);
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator FarmWatcherChangesBankBetweenDirtAndMetal()
        {
            var original = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var playtest = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            Assert.That(playtest, Is.Not.Null);
            foreach (var raven in Object.FindObjectsByType<RavenArrivalLook>())
                raven.enabled = false;
            Assert.That(playtest.Launch(host: true, solo: true), Is.True);
            var deadline = Time.realtimeSinceStartup + 15f;
            while (!NetPlayer.Local && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(NetPlayer.Local, Is.Not.Null);
            var net = NetPlayer.Local;
            var mover = net.GetComponent<PlayerBodyMover>();
            var steps = net.GetComponent<FarmPlayerFootsteps>();
            Assert.That(steps, Is.Not.Null, "The scene should attach audio to the normal spawned player.");
            var bank = typeof(FarmPlayerFootsteps).GetField("previousSurface", BindingFlags.Instance | BindingFlags.NonPublic);
            var current = typeof(FarmPlayerFootsteps).GetField("previous", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var pair in new[] { (Name: "packed dirt", Bank: "Dirt", First: "5"),
                (Name: "metal grating", Bank: "Metal", First: "4") })
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = pair.Name;
                floor.transform.SetPositionAndRotation(new Vector3(0f, 49.5f, 0f), Quaternion.identity);
                floor.transform.localScale = new Vector3(14f, 1f, 18f);
                net.Teleport(new Vector3(0f, 50.12f, -6f), Quaternion.identity);
                Physics.SyncTransforms();
                GameplayCursor.SimulateLocked = true;
                Object.FindAnyObjectByType<AdaptiveMainMenu>()?.SetSessionMenu(false);
                mover.Autopilot = true;
                mover.AutoMove = Vector2.up;
                deadline = Time.realtimeSinceStartup + 8f;
                while ((string)bank.GetValue(steps) != pair.Bank && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(bank.GetValue(steps), Is.EqualTo(pair.Bank));
                Assert.That(((AudioClip)current.GetValue(steps)).name, Is.EqualTo(pair.First));
                Object.Destroy(floor);
                yield return null;
            }
            mover.Autopilot = false;
            GameplayCursor.SimulateLocked = false;
            yield return new ExitPlayMode();
            if (original.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(original);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
