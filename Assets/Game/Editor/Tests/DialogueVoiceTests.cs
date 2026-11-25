using DarkFantasy.Dialogue;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class DialogueVoiceTests
    {
        private DialogueVoiceSettings settings;
        private DialogueVoiceProfile Voice => settings.Resolve("Necromancer");

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<DialogueVoiceSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void TimelineUsesGraphemesAndPunctuationPauses()
        {
            const string line = "А\u0301, Б!";
            var timeline = new DialogueVoiceTimeline(line, Voice);
            Assert.That(timeline.VisibleLength(-.01), Is.Zero);
            Assert.That(timeline.VisibleLength(0d), Is.EqualTo(2));
            Assert.That(timeline.Count, Is.EqualTo(5));
            Assert.That(timeline.IsVoiced(0), Is.True);
            Assert.That(timeline.IsVoiced(1), Is.False);
            Assert.That(timeline.IsVoiced(2), Is.False);
            Assert.That(timeline.IsVoiced(3), Is.True);
            Assert.That(timeline.TimeOf(2) - timeline.TimeOf(1), Is.GreaterThan(timeline.TimeOf(1)));
            Assert.That(timeline.VisibleLength(timeline.Duration), Is.EqualTo(line.Length));
        }

        [Test]
        public void AuthorTempoChangesCadenceWithoutChangingTheVoice()
        {
            const string line = "Your yard chores: feed, water and wool.";
            var frank = settings.Resolve(" Фрэнк ");
            Assert.That(frank, Is.SameAs(settings.Resolve("Frank")));
            Assert.That(frank.PitchHz, Is.LessThan(80f));
            Assert.That(frank.Irregularity, Is.GreaterThan(Voice.Irregularity));
            var normal = new DialogueVoiceTimeline(line, frank);
            var fast = new DialogueVoiceTimeline(line, frank, 1.5f);
            Assert.That(normal.Duration, Is.GreaterThan(new DialogueVoiceTimeline(line, Voice).Duration));
            Assert.That(fast.Duration, Is.EqualTo(normal.Duration / 1.5f).Within(.001f));
            Assert.That(DialogueVoiceTimeline.NormalizeTempo(float.NaN), Is.EqualTo(1f));
        }

        [Test]
        public void TimedLineLeavesRoomToReadAndHandlesAnExpiredBudget()
        {
            const string line = "Если она заговорит, не отвечай.";
            var frank = settings.Resolve("Frank");
            var timed = new DialogueVoiceTimeline(line, frank, availableSeconds: 2f);
            Assert.That(timed.Duration, Is.EqualTo(1.35f).Within(.001f));
            Assert.That(timed.VisibleLength(1.36), Is.EqualTo(line.Length));
            var expired = new DialogueVoiceTimeline(line, frank, availableSeconds: 0f);
            Assert.That(expired.VisibleLength(0d), Is.EqualTo(line.Length));
        }

        [Test]
        public void GraphSupportsOptionalTempoOnLinesAndChoices()
        {
            const string json = @"{""entry_rules_first_match"":[{""node"":""n""}],""nodes"":[
                {""id"":""n"",""text"":""Slow"",""voice_speed"":0.6,""choices"":[
                 {""id"":""c"",""text"":""Quick"",""voice_speed"":1.5,""next"":""end""}]},
                {""id"":""end"",""text"":""Default""}]}";
            var graph = DialogueGraph.Parse(json);
            Assert.That(graph.Find("n").VoiceTempo, Is.EqualTo(.6f));
            Assert.That(graph.Find("n").Choices[0].VoiceTempo, Is.EqualTo(1.5f));
            Assert.That(DialogueVoiceTimeline.NormalizeTempo(graph.Find("end").VoiceTempo), Is.EqualTo(1f));
        }
    }
}
