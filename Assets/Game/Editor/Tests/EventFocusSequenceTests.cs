using System.Reflection;
using DarkFantasy.EventFocus;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class EventFocusSequenceTests
    {
        private GameObject root;
        private EventFocusSource source;
        private EventFocusSequence sequence;
        private static void Set(object obj, string field, object value) => obj.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(obj, value);
        private static void Invoke(object obj, string method) => obj.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(obj, null);
        [SetUp] public void Setup()
        {
            root = new GameObject("Sequence test");
            source = root.AddComponent<EventFocusSource>(); Set(source, "lookTarget", root.transform);
            sequence = root.AddComponent<EventFocusSequence>(); Invoke(sequence, "Awake"); Invoke(sequence, "OnEnable");
        }
        [TearDown] public void Cleanup() { Object.DestroyImmediate(root); }
        private FocusEventStep Step(FocusStepWait wait = FocusStepWait.Signal)
        {
            var step = new FocusEventStep(); Set(step, "wait", wait); Set(step, "seconds", 0f); return step;
        }
        [TestCase(FocusStepWait.Signal, 100d, 1f, false, false)]
        [TestCase(FocusStepWait.Signal, 0d, 1f, true, true)]
        [TestCase(FocusStepWait.Duration, .9d, 1f, true, false)]
        [TestCase(FocusStepWait.Duration, 1d, 1f, false, true)]
        public void WaitRules(FocusStepWait wait, double elapsed, float seconds, bool signalled, bool expected)
            => Assert.That(EventFocusSequence.CanAdvance(wait, elapsed, seconds, signalled), Is.EqualTo(expected));
        [Test] public void SignalWaitKeepsFocusUntilLastStep()
        {
            var first = Step(); var second = Step(); Set(sequence, "steps", new[] { first, second });
            Assert.That(sequence.BeginFor(0), Is.True);
            var token = sequence.StepToken; Invoke(sequence, "Update"); Assert.That(sequence.StepIndex, Is.EqualTo(0));
            Assert.That(sequence.CompleteStep(token), Is.True); Assert.That(sequence.CompleteStep(token), Is.False);
            Invoke(sequence, "Update"); Assert.That(sequence.StepIndex, Is.EqualTo(1)); Assert.That(source.ActiveEventId, Is.Not.Null);
            Assert.That(sequence.CompleteStep(token), Is.False);
            sequence.CompleteStep(sequence.StepToken); Invoke(sequence, "Update");
            Assert.That(sequence.IsRunning, Is.False); Assert.That(source.ActiveEventId, Is.Null);
        }
        [Test] public void PreviousDialogueCannotAdvanceRestart()
        {
            Set(sequence, "steps", new[] { Step() }); sequence.BeginFor(0); string old = sequence.StepToken;
            sequence.BeginFor(0); Assert.That(sequence.CompleteStep(old), Is.False);
            Assert.That(sequence.IsRunning, Is.True);
        }
        [Test] public void TimeoutCancelsSequenceAndNotifiesOnce()
        {
            Set(sequence, "steps", new[] { Step() }); sequence.BeginFor(0);
            int count = 0; source.Ended += _ => count++;
            Set(source, "expires", -1d); Invoke(source, "Update"); Invoke(source, "Update");
            Assert.That(sequence.IsRunning, Is.False); Assert.That(count, Is.EqualTo(1));
        }
        [Test] public void ExitCallbackCanCancelWithoutEnteringNextStep()
        {
            var first = Step(FocusStepWait.Duration); var second = Step(); int entered = 0;
            first.OnExit.AddListener(sequence.Cancel); second.OnEnter.AddListener(_ => entered++);
            Set(sequence, "steps", new[] { first, second }); sequence.BeginFor(0); Invoke(sequence, "Update");
            Assert.That(sequence.IsRunning, Is.False); Assert.That(entered, Is.Zero);
        }
        [Test] public void EnterCallbackCanSignalSynchronously()
        {
            var step = Step(); step.OnEnter.AddListener(token => sequence.CompleteStep(token));
            Set(sequence, "steps", new[] { step }); sequence.BeginFor(0); Invoke(sequence, "Update");
            Assert.That(sequence.IsRunning, Is.False);
        }
        [Test] public void EnterExceptionReleasesFocus()
        {
            var step = Step(); step.OnEnter.AddListener(_ => throw new System.InvalidOperationException("Dialogue failed"));
            Set(sequence, "steps", new[] { step });
            Assert.Throws<System.InvalidOperationException>(() => sequence.BeginFor(0));
            Assert.That(source.ActiveEventId, Is.Null); Assert.That(sequence.IsRunning, Is.False);
        }
        [Test] public void ZeroDurationAdvancesOnlyOneStepPerFrame()
        {
            int entered = 0; var a = Step(FocusStepWait.Duration); var b = Step(FocusStepWait.Duration);
            a.OnEnter.AddListener(_ => entered++); b.OnEnter.AddListener(_ => entered++);
            Set(sequence, "steps", new[] { a, b }); sequence.BeginFor(0);
            Assert.That(entered, Is.EqualTo(1)); Invoke(sequence, "Update");
            Assert.That(entered, Is.EqualTo(2)); Assert.That(sequence.IsRunning, Is.True);
            Invoke(sequence, "Update"); Assert.That(sequence.IsRunning, Is.False);
        }
        [Test] public void DisabledSequenceReleasesSource()
        {
            Set(sequence, "steps", new[] { Step() }); sequence.BeginFor(0); Invoke(sequence, "OnDisable");
            Assert.That(sequence.IsRunning, Is.False); Assert.That(source.ActiveEventId, Is.Null);
        }
    }
}
