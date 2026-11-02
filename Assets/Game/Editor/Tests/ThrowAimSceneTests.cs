using System.Collections;
using System.Reflection;
using System.Text;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class ThrowAimSceneTests
    {
        [UnityTest]
        public IEnumerator RealPlayerThrowsAlongViewAtAllPitches()
        {
            // Load before entering Play so unrelated online voice services never start.
            if (!Application.isPlaying)
            {
                var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/DarkFantasy_Test.unity", OpenSceneMode.Single);
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name == "VoiceChat") root.SetActive(false);
            }
            yield return new EnterPlayMode();
            yield return null;
            yield return null;
            var hands = Object.FindFirstObjectByType<ItemHands>();
            var mover = hands.GetComponent<PlayerZombieMover>();
            var camera = hands.GetComponentInChildren<Camera>();
            var report = new StringBuilder();
            bool success = true;
            foreach (float pitch in new[] { -60f, 0f, 60f })
            {
                typeof(PlayerZombieMover).GetField("pitch", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mover, pitch);
                camera.GetComponent<ZombieHeadCamera>().SendMessage("LateUpdate");
                bool valid = hands.TryGetThrowLaunch(1f, out ThrowLaunch launch);
                float alignment = valid ? Vector3.Dot(launch.Velocity.normalized, camera.transform.forward) : 0f;
                report.AppendLine($"pitch={pitch} valid={valid} camera={camera.transform.forward} origin={launch.Origin} velocity={launch.Velocity} radius={launch.Radius} alignment={alignment}");
                success &= valid && alignment > .999f && launch.Velocity.magnitude > 5f;
                if (pitch < 0f)
                {
                    Vector3 position = launch.Origin;
                    Vector3 velocity = launch.Velocity;
                    for (int i = 0; i < 30; i++)
                        ThrowMath.Step(ref position, ref velocity, launch.Gravity, launch.Damping, .02f);
                    float aboveEye = position.y - camera.transform.position.y;
                    report.AppendLine($"upwardThrowHeightAboveEyeAfter0.6s={aboveEye}");
                    success &= aboveEye > 1f;
                }
            }
            System.IO.File.WriteAllText("Library/throw-aim-scene.txt", report.ToString());
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.That(success, Is.True, report.ToString());
        }
    }
}
