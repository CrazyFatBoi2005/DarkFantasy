using System.Collections;
using DarkFantasy.Castle;
using DarkFantasy.Locomotion;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class CastleHubPropsPlayProbe
    {
        [UnityTest]
        public IEnumerator ClosedArchitectureBlocksAndWalkingEmitsThenSettlesDust()
        {
            yield return new EnterPlayMode();
            EditorSceneManager.LoadSceneInPlayMode(EditorTools.CastleHubAuthoring.ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            var deadline = Time.realtimeSinceStartup + 15f;
            PlayerBodyMover walker;
            CarpetDustSurface carpet;
            do
            {
                yield return null;
                walker = Object.FindAnyObjectByType<PlayerBodyMover>();
                carpet = Object.FindAnyObjectByType<CarpetDustSurface>();
            } while ((!walker || !carpet || !walker.IsGrounded || carpet.TrackedWalkers == 0)
                && Time.realtimeSinceStartup < deadline);

            Assert.That(walker, Is.Not.Null);
            Assert.That(walker.IsGrounded, Is.True);
            Assert.That(carpet && carpet.IsConfigured && carpet.TrackedWalkers > 0, Is.True);
            Assert.That(Physics.Raycast(new Vector3(0, 1f, -10f), Vector3.back, out var gate, 3f), Is.True);
            Assert.That(gate.collider.name, Is.EqualTo("CastleGates"));
            Assert.That(Physics.Raycast(new Vector3(17.7f, -2f, 9f), Vector3.forward, out var door, 3f), Is.True);
            Assert.That(door.collider.name, Is.EqualTo("NecromancerDoor"));
            var particles = carpet.transform.parent.Find("Pooled carpet footstep dust").GetComponent<ParticleSystem>();
            // Drive the real controller without depending on editor focus or input routing.
            var start = walker.transform.position.z;
            var peak = 0;
            walker.Autopilot = true;
            try
            {
                walker.AutoMove = Vector2.up;
                deadline = Time.realtimeSinceStartup + 8f;
                while (walker.transform.position.z - start < 3f && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    peak = Mathf.Max(peak, particles.particleCount);
                }
                walker.AutoMove = Vector2.zero;
                Assert.That(walker.transform.position.z - start, Is.GreaterThanOrEqualTo(3f),
                    $"enabled={walker.isActiveAndEnabled} blocked={GameplayInputGate.Blocks(walker)} input={walker.MoveInput}");
                Assert.That(peak, Is.GreaterThan(0).And.LessThanOrEqualTo(128));
                Assert.That(carpet.EmissionBursts, Is.Positive);
                deadline = Time.realtimeSinceStartup + 5f;
                while (particles.particleCount > 0 && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(particles.particleCount, Is.Zero,
                    $"speed={walker.WorldVelocity.magnitude:F2} emitter time={particles.time:F2} playing={particles.isPlaying}");
                Debug.Log($"[CastleHubPropsPlayProbe] Gate and mail door blocked; scripted walking covered at least 3 metres, carpet emitted {carpet.EmissionBursts} bursts (peak {peak}/128), then settled.");
            }
            finally
            {
                walker.AutoMove = Vector2.zero;
                walker.Autopilot = false;
            }
            yield return new ExitPlayMode();
        }
    }
}
