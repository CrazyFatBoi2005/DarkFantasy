using System.Collections.Generic;
using DarkFantasy.UI;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class UiWindowStackTests
    {
        private sealed class Window : IUiWindow
        {
            public bool Focused;
            public readonly List<bool> FocusHistory = new List<bool>();
            public void SetWindowFocus(bool focused) { Focused = focused; FocusHistory.Add(focused); }
            public void HandleBack() { }
            public void CloseWindow() { }
        }

        [Test]
        public void OpeningAnExistingWindowDoesNotDuplicateIt()
        {
            var stack = new UiWindowStack(); var first = new Window();
            stack.Push(first); stack.Push(first);
            Assert.That(stack.Count, Is.EqualTo(1));
            Assert.That(first.FocusHistory, Is.EqualTo(new[] { true }));
        }

        [Test]
        public void ClosingTheTopRestoresOnlyThePreviousWindow()
        {
            var stack = new UiWindowStack(); var first = new Window(); var second = new Window();
            stack.Push(first); stack.Push(second);
            Assert.That(first.Focused, Is.False);
            Assert.That(second.Focused, Is.True);
            stack.Remove(second);
            Assert.That(stack.Top, Is.SameAs(first));
            Assert.That(first.Focused, Is.True);
            Assert.That(second.Focused, Is.False);
        }

        [Test]
        public void RemovingABuriedWindowDoesNotInterruptTheTop()
        {
            var stack = new UiWindowStack(); var first = new Window(); var second = new Window();
            stack.Push(first); stack.Push(second); stack.Remove(first);
            Assert.That(stack.Top, Is.SameAs(second));
            Assert.That(second.FocusHistory, Is.EqualTo(new[] { true }));
            Assert.That(first.Focused, Is.False);
        }

        [Test]
        public void PromotingAWindowPreservesUniquenessAndFocus()
        {
            var stack = new UiWindowStack(); var first = new Window(); var second = new Window();
            stack.Push(first); stack.Push(second); stack.Push(first);
            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.Top, Is.SameAs(first));
            Assert.That(second.Focused, Is.False);
            stack.Remove(first);
            Assert.That(stack.Top, Is.SameAs(second));
            Assert.That(second.Focused, Is.True);
        }

        [Test]
        public void ClearingDoesNotTemporarilyFocusBuriedWindows()
        {
            var stack = new UiWindowStack(); var first = new Window(); var second = new Window();
            stack.Push(first); stack.Push(second);
            var removed = stack.Clear();
            Assert.That(removed, Is.EqualTo(new IUiWindow[] { first, second }));
            Assert.That(stack.Count, Is.Zero);
            Assert.That(stack.Top, Is.Null);
            Assert.That(first.FocusHistory, Is.EqualTo(new[] { true, false }));
            Assert.That(second.FocusHistory, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void RemovingAnUnknownWindowDoesNotChangeFocus()
        {
            var stack = new UiWindowStack(); var first = new Window();
            stack.Push(first);
            Assert.That(stack.Remove(new Window()), Is.False);
            Assert.That(first.FocusHistory, Is.EqualTo(new[] { true }));
        }
    }
}
