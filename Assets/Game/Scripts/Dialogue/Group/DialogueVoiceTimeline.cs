using System;
using System.Globalization;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    /// <summary>One clock for the text elements and the sounds they trigger.</summary>
    public sealed class DialogueVoiceTimeline
    {
        internal const float LeadIn = .035f;
        private const float ReadingTail = .65f;
        private const float MaxRevealSeconds = 16f;

        private readonly int[] starts;
        private readonly float[] offsets;

        public string Text { get; }
        public int Count => starts.Length;
        public float Duration => Count > 0 ? offsets[Count - 1] : 0f;

        public DialogueVoiceTimeline(string text, DialogueVoiceProfile voice, float tempo = 0f,
            float availableSeconds = float.PositiveInfinity)
        {
            Text = text ?? "";
            starts = StringInfo.ParseCombiningCharacters(Text);
            offsets = new float[starts.Length];
            float interval = 1f / (Mathf.Max(1f, voice.LettersPerSecond) * NormalizeTempo(tempo));
            for (int i = 1; i < starts.Length; i++)
            {
                int previous = i - 1;
                float cadence = 1f + voice.Irregularity * (Variation(previous) - .5f);
                offsets[i] = offsets[previous] + interval * cadence * PauseAfter(Text[starts[previous]]);
            }

            float available = Mathf.Clamp(availableSeconds - ReadingTail, 0f, MaxRevealSeconds);
            if (Duration > available)
            {
                float scale = available / Duration;
                for (int i = 1; i < offsets.Length; i++) offsets[i] *= scale;
            }
        }

        internal static float ReadingSeconds(string text, string speaker, float tempo, float existingReading, float maxReading,
            DialogueVoiceProfile profile = null)
        {
            var voice = profile ?? DialogueVoiceSettings.Current.Resolve(speaker);
            var timeline = new DialogueVoiceTimeline(text, voice, tempo);
            return Mathf.Clamp(timeline.Duration + ReadingTail + LeadIn, existingReading, maxReading);
        }

        public static float NormalizeTempo(float tempo)
            => tempo > 0f && !float.IsInfinity(tempo) ? Mathf.Clamp(tempo, .35f, 3f) : 1f;

        public int VisibleLength(double elapsed)
        {
            if (Count == 0 || elapsed < 0d) return 0;
            int low = 0, high = Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (offsets[mid] <= elapsed) low = mid + 1;
                else high = mid;
            }
            return low == Count ? Text.Length : starts[low];
        }

        public float TimeOf(int element) => offsets[element];

        public bool IsVoiced(int element)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(Text, starts[element]);
            return category == UnicodeCategory.UppercaseLetter || category == UnicodeCategory.LowercaseLetter
                || category == UnicodeCategory.TitlecaseLetter || category == UnicodeCategory.ModifierLetter
                || category == UnicodeCategory.OtherLetter || category == UnicodeCategory.DecimalDigitNumber;
        }

        internal float PitchVariation(int element) => Variation(element + Text[starts[element]]);

        private static float Variation(int seed)
        {
            uint hash = unchecked((uint)(seed + 1) * 2654435761u);
            return ((hash ^ (hash >> 13)) & 255u) / 255f;
        }

        private static float PauseAfter(char character)
        {
            switch (character)
            {
                case '.': case '!': case '?': case '…': case '\n': case '\r': return 3.4f;
                case ',': case ';': case ':': case '—': case '–': return 2.15f;
                default: return char.IsWhiteSpace(character) ? 1.3f : 1f;
            }
        }
    }
}
