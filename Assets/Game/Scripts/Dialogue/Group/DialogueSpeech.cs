using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Public speech facade of the dialogue system. Other systems (for example the necromancer-hints raven) use it to
    /// show a line in the common dialogue typography without owning a conversation. It is purely local: nothing here
    /// touches the network, and it does not need a <see cref="DialogueDirector"/> in the scene.
    /// </summary>
    public static class DialogueSpeech
    {
        internal static bool AdvancePressed(Keyboard keyboard, bool allowEscape = false)
            => keyboard != null && (DarkFantasy.UI.ControlBindings.ConfirmPressed(keyboard)
                || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                || keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame
                || keyboard.fKey.wasPressedThisFrame || allowEscape && keyboard.escapeKey.wasPressedThisFrame);

        /// <summary>Reading time used when a line has no audio: at least 3 s, 12 characters per second, at most 14 s.</summary>
        public const float MinReadingSeconds = 3f, CharsPerSecond = 12f, MaxReadingSeconds = 14f;

        private static Font font;
        private static DialogueSpeechOverlay overlay;
        private static readonly SubtitleQueue queue = new SubtitleQueue();
        private static int escapeHandledFrame = -1;

        internal static bool ReservesEscape => escapeHandledFrame == Time.frameCount || queue.Active?.OnAdvance != null;

        /// <summary>
        /// The shared dialogue role inherits the approved gameplay HUD typeface.
        /// </summary>
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = DarkFantasy.UI.UiPrefabLibrary.Source<Text>("Text/Dialogue").font;
                return font;
            }
        }

        /// <summary>True when the shared dialogue font was found (false means the built-in fallback is in use).</summary>
        public static bool UsesDialogueFont => Font != null;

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
            => EnqueueSubtitle(speaker, text, seconds, false, 0f);

        public static IDisposable ShowVoicedSubtitle(string speaker, string text, float seconds, float tempo = 0f,
            Action onAdvance = null, DialogueVoiceProfile profile = null)
            => EnqueueSubtitle(speaker, text, seconds, true, tempo, onAdvance, profile);

        private static IDisposable EnqueueSubtitle(string speaker, string text, float seconds, bool voiced, float tempo,
            Action onAdvance = null, DialogueVoiceProfile profile = null)
        {
            if (!Application.isPlaying) return NullHandle.Instance;
            if (string.IsNullOrEmpty(text)) return NullHandle.Instance;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) seconds = ReadingSeconds(text);
            EnsureOverlay();
            int id = queue.Add(speaker ?? "", text, seconds, Time.unscaledTimeAsDouble, voiced, tempo, onAdvance, profile);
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
        private static void ResetStatics() { font = null; overlay = null; queue.Clear(); escapeHandledFrame = -1; }

        internal static void MarkEscapeHandled() => escapeHandledFrame = Time.frameCount;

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
            public float Seconds, VoiceTempo;
            public bool Voiced;
            public Action OnAdvance;
            public DialogueVoiceProfile Profile;
            public double StartedAt;
        }

        private readonly List<Entry> pending = new List<Entry>();
        private int nextId = 1;
        public Entry Active { get; private set; }
        public int PendingCount => pending.Count;

        public int Add(string speaker, string text, float seconds, double now, bool voiced = false, float tempo = 0f,
            Action onAdvance = null, DialogueVoiceProfile profile = null)
        {
            var entry = new Entry
            {
                Id = nextId++, Speaker = speaker ?? "", Text = text ?? "", Seconds = Math.Max(.1f, seconds),
                Voiced = voiced, VoiceTempo = tempo, OnAdvance = onAdvance, Profile = profile
            };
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
        private SubtitleStripView view;
        private int shownId, shownFrame, visibleLength = int.MaxValue;
        private readonly DialogueVoicePlayer voice = new DialogueVoicePlayer();

        private void Update()
        {
            if (DialogueSpeech.Queue.Update(Time.unscaledTimeAsDouble)) Refresh();
            var active = DialogueSpeech.Queue.Active;
            bool canInteract = active != null && !DarkFantasy.UI.AdaptiveMainMenu.IsOpen
                && !DarkFantasy.UI.WindowRouter.HasOpenWindows && !DarkFantasy.Castle.NecromancerOrb.ReservesEscape;
            if (canvas != null) canvas.gameObject.SetActive(canInteract);
            if (active == null || !active.Voiced) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame &&
                (active.OnAdvance != null || RectTransformUtility.RectangleContainsScreenPoint(view.Root, mouse.position.ReadValue()));
            if (canInteract && shownFrame != Time.frameCount
                && (click || DialogueSpeech.AdvancePressed(keyboard, allowEscape: active.OnAdvance != null)))
            {
                if (active.OnAdvance != null && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    DialogueSpeech.MarkEscapeHandled();
                if (!voice.Reveal()) active.OnAdvance?.Invoke();
            }
            if (active == DialogueSpeech.Queue.Active) UpdateVisibleText(active);
        }

        private void UpdateVisibleText(SubtitleQueue.Entry active)
        {
            int length = voice.VisibleLength;
            if (length == visibleLength) return;
            visibleLength = length;
            DialogueVoicePlayer.SetVisibleText(view.Body, active.Text, length);
        }

        private void OnDestroy()
        {
            voice.Stop();
            if (canvas != null) Destroy(canvas.gameObject);
        }

        public void Refresh()
        {
            var active = DialogueSpeech.Queue.Active;
            if (active == null)
            {
                voice.Stop();
                if (view != null) view.Root.gameObject.SetActive(false);
                shownId = 0;
                return;
            }
            if (canvas == null)
            {
                canvas = DialogueUi.MakeCanvas(transform, "Dialogue subtitles", 230);
                view = SubtitleStripView.Build(canvas.transform);
            }
            if (shownId != active.Id)
            {
                shownId = active.Id;
                shownFrame = Time.frameCount;
                view.Set(active.Speaker, active.Text);
                voice.Stop();
                if (active.Voiced)
                    voice.Play(gameObject, active.Speaker, active.Text, active.VoiceTempo, active.Seconds, profile: active.Profile);
                visibleLength = int.MaxValue;
                UpdateVisibleText(active);
            }
            view.Root.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// The subtitle strip: speaker and line at the bottom of the screen, in the equipment window's look. A near-black,
    /// slightly transparent panel with the thin paired frame, sized to the line (short lines get a short panel), the
    /// speaker in cold grey-blue capitals above bone-coloured text. It replaced the pale paper strip, which glared against
    /// the dark Ashen Night palette. Public so editor captures can draw it without a running conversation.
    /// </summary>
    public sealed class SubtitleStripView
    {
        private const float MaxTextWidth = 900f, MinPanelWidth = 240f;
        private const float HorizontalPadding = 22f, TopPadding = 10f, BottomPadding = 10f, SpeakerGap = 3f;
        public RectTransform Root { get; private set; }
        public Text Speaker { get; private set; }
        public Text Body { get; private set; }

        public static SubtitleStripView Build(Transform canvas)
        {
            var v = new SubtitleStripView();
            v.Root=DarkFantasy.UI.UiPrefabLibrary.Instantiate("Dialogue/Subtitle",canvas);
            v.Speaker=DarkFantasy.UI.UiPrefabLibrary.Require<Text>(v.Root,"Speaker");
            v.Body=DarkFantasy.UI.UiPrefabLibrary.Require<Text>(v.Root,"Text");
            v.Root.gameObject.SetActive(false);
            return v;
        }

        /// <summary>Shows a line and fits the panel to it.</summary>
        public void Set(string speaker, string text)
        {
            bool hasSpeaker = !string.IsNullOrEmpty(speaker);
            // Letter-spaced capitals read as a label, not as part of the sentence.
            Speaker.text = hasSpeaker ? string.Join(" ", speaker.ToUpperInvariant().ToCharArray()).Replace("   ", "  ") : string.Empty;
            Speaker.gameObject.SetActive(hasSpeaker);
            DialogueVoicePlayer.SetVisibleText(Body, text, int.MaxValue);

            float textWidth = Mathf.Min(MaxTextWidth, Body.preferredWidth + 2f);
            if (hasSpeaker) textWidth = Mathf.Max(textWidth, Mathf.Min(MaxTextWidth, Speaker.preferredWidth + 2f));
            // The prefab labels start at zero width, so measuring height before assigning width can wrap the speaker.
            Speaker.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
            Body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
            float speakerHeight = hasSpeaker ? Speaker.preferredHeight : 0f;
            float bodyHeight = Body.preferredHeight;

            Speaker.rectTransform.sizeDelta = new Vector2(textWidth, speakerHeight);
            Speaker.rectTransform.anchoredPosition = new Vector2(0f, -TopPadding);
            float bodyTop = TopPadding + (hasSpeaker ? speakerHeight + SpeakerGap : 0f);
            Body.rectTransform.sizeDelta = new Vector2(textWidth, bodyHeight);
            Body.rectTransform.anchoredPosition = new Vector2(0f, -bodyTop);
            Root.sizeDelta = new Vector2(Mathf.Max(MinPanelWidth, textWidth + HorizontalPadding * 2f),
                bodyTop + bodyHeight + BottomPadding);
        }
    }
}
