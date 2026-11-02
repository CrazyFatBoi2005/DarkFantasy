using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public class TerminalTextTests
    {
        [TestCase("A")]
        [TestCase("Я")]
        [TestCase("Ё")]
        [TestCase("?")]
        public void FiveWrongGlyphsThenCorrectGlyph(string value)
        {
            var seen = new System.Collections.Generic.HashSet<char>();
            for (int attempt = 0; attempt < 5; attempt++)
            {
                string frame = TerminalText.Frame(value, attempt, 123);
                Assert.That(frame, Is.Not.EqualTo(value));
                Assert.That(seen.Add(frame[0]), Is.True, "Each attempt must visibly replace the previous glyph.");
            }
            Assert.That(TerminalText.Frame(value, 5, 123), Is.EqualTo(value));
        }

        [Test]
        public void NextGlyphStartsOnlyAfterPreviousGlyphResolves()
        {
            Assert.That(TerminalText.Frame("AB", 4, 1)[1], Is.EqualTo(' '));
            Assert.That(TerminalText.Frame("AB", 5, 1), Is.EqualTo("A "));
            Assert.That(TerminalText.Frame("AB", 6, 1)[0], Is.EqualTo('A'));
            Assert.That(TerminalText.Frame("AB", 6, 1)[1], Is.Not.EqualTo('B'));
            Assert.That(TerminalText.Frame("AB", 11, 1), Is.EqualTo("AB"));
        }

        [Test]
        public void WhitespaceAndBothLanguagesRemainExactWhenComplete()
        {
            const string value = "  Ёжик\n JOIN\t12";
            Assert.That(TerminalText.Frame(value, 0, 42)[6], Is.EqualTo('\n'));
            Assert.That(TerminalText.Frame(value, TerminalText.VisibleGlyphCount(value) * 6, 42), Is.EqualTo(value));
            Assert.That(TerminalText.Frame("", 0, 0), Is.Empty);
        }

        [Test]
        public void ScramblingDoesNotConsumeGameplayRandomState()
        {
            var previous = Random.state;
            try
            {
                Random.InitState(42);
                var expected = Random.state;
                TerminalText.Frame("HELLO", 2, 11);
                Assert.That(Random.state, Is.EqualTo(expected));
            }
            finally { Random.state = previous; }
        }

        [Test]
        public void RenderingKeepsSourceTextAndLayoutIntact()
        {
            var go = new GameObject("Reveal test", typeof(RectTransform), typeof(TerminalText));
            try
            {
                var label = go.GetComponent<TerminalText>();
                label.font = MenuUi.Font;
                label.text = "ПОДКЛЮЧЕНИЕ";
                label.Replay();
                label.ReviewStep = 2;
                label.Rebuild(CanvasUpdate.PreRender);
                Assert.That(label.text, Is.EqualTo("ПОДКЛЮЧЕНИЕ"));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
