using DarkFantasy.EventFocus;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class EventFocusTests
    {
        private GameObject player, target;
        private EventFocusPlayer focus;
        [SetUp] public void SetUp()
        {
            player = new GameObject("Focus test player");
            var camera = new GameObject("Eye").AddComponent<Camera>();
            camera.transform.SetParent(player.transform);
            focus = player.AddComponent<EventFocusPlayer>(); focus.SetView(camera);
            target = new GameObject("Event target"); target.transform.position = Vector3.right * 5;
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(player); if (target != null) Object.DestroyImmediate(target);
        }
        [TestCase(FocusAudience.All, 2ul, 1ul, 100f, 1f, true)]
        [TestCase(FocusAudience.Initiator, 1ul, 1ul, 100f, 1f, true)]
        [TestCase(FocusAudience.Initiator, 2ul, 1ul, 0f, 1f, false)]
        [TestCase(FocusAudience.Radius, 2ul, 1ul, 5f, 5f, true)]
        [TestCase(FocusAudience.Radius, 2ul, 1ul, 5.001f, 5f, false)]
        [TestCase(FocusAudience.Radius, 2ul, 1ul, 0f, -1f, false)]
        public void AudienceBoundary(FocusAudience mode, ulong id, ulong initiator, float distance, float radius, bool expected)
        {
            Assert.That(EventFocusPlayer.Includes(mode, id, initiator, Vector3.right * distance, Vector3.zero, radius), Is.EqualTo(expected));
        }
        [Test] public void TurnIsFrameRateIndependent()
        {
            var one = EventFocusPlayer.Turn(Quaternion.identity, Vector3.right, 90, .5f);
            var split = Quaternion.identity;
            for (int i = 0; i < 30; i++) split = EventFocusPlayer.Turn(split, Vector3.right, 90, 1f / 60f);
            Assert.That(Quaternion.Angle(one, split), Is.LessThan(.05f));
        }
        [Test] public void ZeroDirectionPreservesView()
        {
            var rotation = Quaternion.Euler(12, 37, 0);
            Assert.That(EventFocusPlayer.Turn(rotation, Vector3.zero, 500, 1), Is.EqualTo(rotation));
        }
        [Test] public void DuplicateDoesNotExtendOrReacquire()
        {
            Assert.That(Begin("a"), Is.True); Assert.That(Begin("a"), Is.False);
            Assert.That(focus.Complete("a"), Is.True); Assert.That(focus.Complete("a"), Is.False);
            Assert.That(Begin("a"), Is.False);
        }
        [Test] public void OldCompletionCannotReleaseReplacement()
        {
            Begin("a"); Begin("b");
            Assert.That(focus.Complete("a"), Is.False);
            Assert.That(focus.ActiveEventId, Is.EqualTo("b"));
            Assert.That(player.GetComponent<PlayerActionLocks>().IsBlocked, Is.True);
        }
        [Test] public void CompletionPreservesIndependentLock()
        {
            var gate = player.GetComponent<PlayerActionLocks>(); var lease = gate.Acquire();
            Begin("a"); focus.Complete("a");
            Assert.That(gate.IsBlocked, Is.True); lease.Dispose(); lease.Dispose();
            Assert.That(gate.IsBlocked, Is.False);
        }
        [Test] public void TargetDestructionReleasesFocus()
        {
            Begin("a"); Object.DestroyImmediate(target);
            Invoke("LateUpdate"); Assert.That(focus.IsFocusing, Is.False);
        }
        [Test] public void DisabledParticipantReleasesFocus()
        {
            Begin("a"); Invoke("OnDisable");
            Assert.That(player.GetComponent<PlayerActionLocks>().IsBlocked, Is.False);
        }
        [Test] public void MissingViewCannotLockPlayer()
        {
            focus.SetView(null); Assert.That(Begin("a"), Is.False);
            Assert.That(player.GetComponent<PlayerActionLocks>().IsBlocked, Is.False);
        }
        [TestCase(0f)] [TestCase(-1f)] [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)]
        public void InvalidTimeoutCannotLockPlayer(float timeout)
        {
            Assert.That(focus.Begin("a", target.transform, default, 540, timeout), Is.False);
        }
        [Test] public void TimeoutReleasesOnlyOwnLock()
        {
            Begin("a");
            var field = typeof(EventFocusPlayer).GetField("expires", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field.SetValue(focus, -1d);
            Invoke("LateUpdate"); Assert.That(focus.IsFocusing, Is.False);
        }
        [Test] public void AuthoredDurationCanFollowSimulationTime()
        {
            const float timeout = 8f;
            var clock = Time.timeAsDouble;
            Assert.That(focus.Begin("simulation", target.transform, default, 540, timeout, useSimulationClock: true), Is.True);
            var field = typeof(EventFocusPlayer).GetField("expires", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That((double)field.GetValue(focus), Is.EqualTo(clock + timeout).Within(.01d));
        }
        [Test] public void FocusDoesNotEnableDisabledMovement()
        {
            var mover = player.AddComponent<FirstPersonController>(); mover.enabled = false;
            Begin("a"); focus.Complete("a"); Assert.That(mover.enabled, Is.False);
        }
        private void Invoke(string method) => typeof(EventFocusPlayer)
            .GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(focus, null);
        private bool Begin(string id) => focus.Begin(id, target.transform, target.transform.position, 540, 8);
    }
}
