using DarkFantasy.Checks;
using DarkFantasy.Equipment;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class ImmersiveDiceCheckTests
    {
        [Test]
        public void TimelineKeepsResultBehindClosedEyesAndThenReopens()
        {
            Assert.AreEqual(DicePresentationPhase.ClosingEyes, ImmersiveDiceCheck.PhaseAt(.2f, .5f, 1, 1, .5f));
            Assert.AreEqual(DicePresentationPhase.Rolling, ImmersiveDiceCheck.PhaseAt(.6f, .5f, 1, 1, .5f));
            Assert.AreEqual(DicePresentationPhase.Result, ImmersiveDiceCheck.PhaseAt(2, .5f, 1, 1, .5f));
            Assert.AreEqual(1, ImmersiveDiceCheck.LidClosure(2, .5f, 1, 1, .5f));
            Assert.AreEqual(DicePresentationPhase.OpeningEyes, ImmersiveDiceCheck.PhaseAt(2.75f, .5f, 1, 1, .5f));
            Assert.AreEqual(.5f, ImmersiveDiceCheck.LidClosure(2.75f, .5f, 1, 1, .5f), .001f);
            Assert.AreEqual(0, ImmersiveDiceCheck.LidClosure(4, .5f, 1, 1, .5f));
            Assert.AreEqual(DicePresentationPhase.Idle, ImmersiveDiceCheck.PhaseAt(4, .5f, 1, 1, .5f));
        }

        [Test]
        public void DisableRestoresOriginalReadersAndDeliversCommittedResult()
        {
            var host = new GameObject("Check test"); var readers = new GameObject("Readers");
            var oldLock = Cursor.lockState; var oldVisible = Cursor.visible;
            try
            {
                var first = readers.AddComponent<Light>(); var second = readers.AddComponent<AudioSource>(); second.enabled = false;
                var check = host.AddComponent<ImmersiveDiceCheck>();
                check.SetInputReaders(first, second, first, check);
                bool complete = false;
                Assert.IsTrue(check.TryPresent(Characteristic.Charisma, new DiceCheckResult(20, -9, 15), _ => complete = true));
                Assert.IsFalse(first.enabled); Assert.IsFalse(second.enabled);
                Assert.IsFalse(check.TryPresent(Characteristic.Intelligence, new DiceCheckResult(1, 0, 12)));
                Assert.AreEqual(20, check.LastResult.Natural);
                Assert.IsFalse(check.LastResult.Success, "Presentation must not invent critical success rules.");
                check.enabled = false;
                typeof(ImmersiveDiceCheck).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(check, null); // Invoke lifecycle directly; SendMessage on non-running EditMode behaviours asserts in Unity.
                Assert.IsTrue(first.enabled); Assert.IsFalse(second.enabled); Assert.IsTrue(complete);
                Assert.IsFalse(check.IsPresenting); Assert.AreEqual(oldLock, Cursor.lockState); Assert.AreEqual(oldVisible, Cursor.visible);
                Assert.AreEqual(20, check.LastResult.Natural, "Cancellation keeps already resolved outcome.");
            }
            finally { Object.DestroyImmediate(host); Object.DestroyImmediate(readers); Cursor.lockState = oldLock; Cursor.visible = oldVisible; }
        }

        [Test]
        public void QueuedPresentationCannotOverwritePreviousCompletion()
        {
            var host = new GameObject("Check test");
            try
            {
                var check = host.AddComponent<ImmersiveDiceCheck>();
                int delivered = 0;
                check.StrainChanged += active => { if (!active && delivered == 0) check.TryPresent(Characteristic.Strength, new DiceCheckResult(19, 0, 10)); };
                check.TryPresent(Characteristic.Intelligence, new DiceCheckResult(3, 1, 10), r => delivered = r.Natural);
                check.Cancel();
                Assert.AreEqual(3, delivered);
                Assert.AreEqual(19, check.LastResult.Natural);
                check.Cancel();
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void ReopeningDoesNotResolveOrChangeProvidedAdvantageResult()
        {
            var host = new GameObject("Check test");
            try
            {
                var check = host.AddComponent<ImmersiveDiceCheck>();
                var resolved = DiceCheck.Resolve(2, 18, true, false, 3, 21);
                Assert.IsTrue(check.TryPresent(Characteristic.Intelligence, resolved)); check.Cancel();
                Assert.IsTrue(check.TryPresent(Characteristic.Intelligence, resolved));
                Assert.AreEqual(18, check.LastResult.Natural); Assert.AreEqual(21, check.LastResult.Total); Assert.IsTrue(check.LastResult.Success);
                check.Cancel();
                Assert.IsFalse(check.TryPresent(Characteristic.Charisma, new DiceCheckResult(0, 0, 10)));
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
