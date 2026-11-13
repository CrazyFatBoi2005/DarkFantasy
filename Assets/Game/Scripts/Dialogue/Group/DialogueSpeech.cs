using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Public speech facade of the dialogue system. Other systems (for example the necromancer-hints raven) use it to
    /// show a line in the common dialogue typography without owning a conversation. It is purely local: nothing here
    /// touches the network, and it does not need a <see cref="DialogueDirector"/> in the scene.
    /// </summary>
    public static class DialogueSpeech
    {
        /// <summary>Reading time used when a line has no audio: at least 3 s, 12 characters per second, at most 14 s.</summary>
        public const float MinReadingSeconds = 3f, CharsPerSecond = 12f, MaxReadingSeconds = 14f;

        private static Font font;
        private static DialogueSpeechOverlay overlay;
        private static readonly SubtitleQueue queue = new SubtitleQueue();

        /// <summary>
        /// The one dialogue font of the game (Inter, shipped as <c>Resources/Fonts/DialogueInter</c>; it covers Cyrillic).
        /// Falls back to Unity's built-in font when the resource is missing, so the property never returns null.
        /// </summary>
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = Resources.Load<Font>("Fonts/DialogueInter");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>True when the shared dialogue font was found (false means the built-in fallback is in use).</summary>
        public static bool UsesDialogueFont => Resources.Load<Font>("Fonts/DialogueInter") != null;

        /// <summary>Replaces the font for every dialogue view created from now on. Null restores the default lookup.</summary>
        public static void ConfigureFont(Font value) { font = value; }

        /// <summary>
        /// Seconds a line needs to be read when there is no audio. Clamped on both ends so a one-word line stays
        /// visible and a long paragraph never stalls the story.
        /// </summary>
        public static float ReadingSeconds(string text)
            => DialogueTiming.ReadingSeconds(text, MinReadingSeconds, CharsPerSecond, MaxReadingSeconds);

        /// <summary>
        /// Shows a subtitle at the bottom of this player's screen in the dialogue look. Dispose the result to hide it
        /// early. Several calls queue in call order (first in, first out, at most
        /// <see cref="SubtitleQueue.MaxPending"/> waiting; the oldest waiting one is dropped first). The visible time of
        /// a subtitle starts when it becomes visible; <paramref name="seconds"/> of zero or less uses
        /// <see cref="ReadingSeconds"/>. Outside Play Mode nothing can be shown and a no-op handle is returned.
        /// </summary>
        public static IDisposable ShowSubtitle(string speaker, string text, float seconds)
        {
            if (!Application.isPlaying) return NullHandle.Instance;
            if (string.IsNullOrEmpty(text)) return NullHandle.Instance;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) seconds = ReadingSeconds(text);
            EnsureOverlay();
            int id = queue.Add(speaker ?? "", text, seconds, Time.unscaledTimeAsDouble);
            overlay.Refresh();
            return new Handle(id);
        }

        /// <summary>Hides the visible subtitle and drops every waiting one.</summary>
        public static void ClearSubtitles()
        {
            queue.Clear();
            if (overlay != null) overlay.Refresh();
        }

        /// <summary>Text of the visible subtitle, or null when none is shown.</summary>
        public static string ActiveSubtitleText => queue.Active != null ? queue.Active.Text : null;
        /// <summary>Speaker of the visible subtitle, or null when none is shown.</summary>
        public static string ActiveSubtitleSpeaker => queue.Active != null ? queue.Active.Speaker : null;
        /// <summary>Number of subtitles waiting behind the visible one.</summary>
        public static int PendingSubtitleCount => queue.PendingCount;

        internal static SubtitleQueue Queue => queue;

        private static void EnsureOverlay()
        {
            if (overlay != null) return;
            var go = new GameObject("Dialogue Speech") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            overlay = go.AddComponent<DialogueSpeechOverlay>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { font = null; overlay = null; queue.Clear(); }

        private sealed class NullHandle : IDisposable
        {
            public static readonly NullHandle Instance = new NullHandle();
            public void Dispose() { }
        }

        private sealed class Handle : IDisposable
        {
            private int id;
            public Handle(int id) { this.id = id; }
            public void Dispose()
            {
                if (id == 0) return;
                int local = id; id = 0;
                if (queue.Remove(local, Time.unscaledTimeAsDouble) && overlay != null) overlay.Refresh();
            }
        }
    }

    /// <summary>
    /// Deterministic subtitle scheduling with an explicit clock, so it can be tested without a scene. First in, first
    /// out; a subtitle's visible time starts when it becomes the active one.
    /// </summary>
    public sealed class SubtitleQueue
    {
        public const int MaxPending = 6;

        public sealed class Entry
        {
            public int Id;
            public string Speaker, Text;
            public float Seconds;
            public double StartedAt;
        }

        private readonly List<Entry> pending = new List<Entry>();
        private int nextId = 1;
        public Entry Active { get; private set; }
        public int PendingCount => pending.Count;

        public int Add(string speaker, string text, float seconds, double now)
        {
            var entry = new Entry { Id = nextId++, Speaker = speaker ?? "", Text = text ?? "", Seconds = Math.Max(.1f, seconds) };
            if (Active == null) { Active = entry; entry.StartedAt = now; return entry.Id; }
            if (pending.Count >= MaxPending) pending.RemoveAt(0);
            pending.Add(entry);
            return entry.Id;
        }

        /// <summary>Removes a subtitle (visible or waiting). Returns true when something visible or queued changed.</summary>
        public bool Remove(int id, double now)
        {
            if (Active != null && Active.Id == id) { Promote(now); return true; }
            for (int i = 0; i < pending.Count; i++)
                if (pending[i].Id == id) { pending.RemoveAt(i); return true; }
            return false;
        }

        /// <summary>Expires the visible subtitle when its time is over and shows the next one. True when the visible text changed.</summary>
        public bool Update(double now)
        {
            if (Active == null || now < Active.StartedAt + Active.Seconds) return false;
            Promote(now); return true;
        }

        public void Clear() { Active = null; pending.Clear(); }

        private void Promote(double now)
        {
            if (pending.Count == 0) { Active = null; return; }
            Active = pending[0]; pending.RemoveAt(0); Active.StartedAt = now;
        }
    }

    /// <summary>Scene-less host of the subtitle strip. Created on first use and kept across scene loads.</summary>
    internal sealed class DialogueSpeechOverlay : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform strip;
        private Text speaker, body;
        private int shownId;

        private void Update()
        {
            if (DialogueSpeech.Queue.Update(Time.unscaledTimeAsDouble)) Refresh();
        }

        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

        public void Refresh()
        {
            var active = DialogueSpeech.Queue.Active;
            if (active == null) { if (strip != null) strip.gameObject.SetActive(false); shownId = 0; return; }
            EnsureUi();
            if (shownId != active.Id)
            {
                shownId = active.Id;
                speaker.text = (active.Speaker ?? "").ToUpperInvariant();
                speaker.gameObject.SetActive(!string.IsNullOrEmpty(active.Speaker));
                body.text = active.Text;
            }
            strip.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(strip);
        }

        private void EnsureUi()
        {
            if (canvas != null) return;
            canvas = DialogueUi.MakeCanvas(transform, "Dialogue subtitles", 230);
            strip = DialogueUi.Rect("Subtitle", canvas.transform);
            strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(.5f, 0f);
            strip.sizeDelta = new Vector2(1100f, 90f); strip.anchoredPosition = new Vector2(0f, 150f);
            DialogueUi.Paper(strip, DialogueLook.Paper);
            DialogueUi.VerticalLayout(strip, new RectOffset(32, 32, 14, 16), 4f, true);
            speaker = DialogueUi.Label(DialogueUi.Rect("Speaker", strip), 22, DialogueLook.SpeakerInk, TextAnchor.MiddleCenter, true);
            body = DialogueUi.Label(DialogueUi.Rect("Text", strip), 32, DialogueLook.Ink, TextAnchor.MiddleCenter, true);
            body.verticalOverflow = VerticalWrapMode.Overflow; speaker.verticalOverflow = VerticalWrapMode.Overflow;
            strip.gameObject.SetActive(false);
        }
    }
}
