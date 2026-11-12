using System;

namespace DarkFantasy.Dialogue
{
    public static class DialogueTiming
    {
        /// <summary>
        /// Reading time used when there is no audio. Clamped on both ends so a one-word line is still readable
        /// and a long localized paragraph never stalls a shared conversation.
        /// </summary>
        public static float ReadingSeconds(string text, float minSeconds = 2f, float charsPerSecond = 16f, float maxSeconds = 14f)
        {
            int length = string.IsNullOrEmpty(text) ? 0 : text.Length;
            float raw = charsPerSecond > 0f ? length / charsPerSecond : minSeconds;
            return Math.Min(Math.Max(raw, minSeconds), Math.Max(minSeconds, maxSeconds));
        }
    }
}
