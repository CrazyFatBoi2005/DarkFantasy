using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.Hints
{
    public enum HintTextShowWhen : byte { RunStart = 0, SpeechStart = 1, SpeechEnd = 2, Manual = 3 }
    public enum HintTextHideWhen : byte { Manual = 0, TaskDone = 1 }
    public enum HintSignalWhen : byte { RunStart = 0, SpeechStart = 1, Manual = 2 }

    [Serializable]
    public struct HintLineAuthoring
    {
        [TextArea(1, 4)] public string text;
        [Tooltip("Optional voice clip. Missing audio is the normal case: reading time is used.")] public AudioClip clip;
        [Tooltip("0 = clip length, or reading time of the text.")] [Min(0f)] public float seconds;
        [Tooltip("Tempo multiplier for synthesized speech. 0 uses the speaker profile.")] [Range(0f, 3f)] public float voiceTempo;
    }

    [Serializable]
    public struct HintTextLink
    {
        public HintWorldText text;
        [Tooltip("Shown for the recipients of the run at this moment. Skipping the speech never hides it.")] public HintTextShowWhen show;
        [Tooltip("TaskDone hides it for the player who did the task. Manual leaves it to a script.")] public HintTextHideWhen hide;
    }

    [Serializable]
    public struct HintSignalLink
    {
        public HintSignal signal;
        public HintSignalWhen activate;
    }

    /// <summary>
    /// One scripted hint, assembled in the Inspector. No code per line: fill the lines, pick the audience, drag in the route, the world texts,
    /// the barriers and signals it controls, and wire a trigger component (area, stage method, barrier contact) to <see cref="Trigger"/>.
    ///
    /// What the links do (all on the server, replicated):
    ///   - World texts are shown at the chosen moment and hidden when the taught action is reported (or by script). Skip never hides them.
    ///   - Barriers in <see cref="barriersOpenedOnTaskDone"/> admit the player (or the team, per barrier mode) when the action is reported.
    ///     Hearing or skipping the speech never admits anybody.
    ///   - Signals are activated at the chosen moment; their own completion condition completes them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintEncounter : MonoBehaviour
    {
        private static readonly Dictionary<string, HintEncounter> registry = new Dictionary<string, HintEncounter>();
        public static HintEncounter Find(string id) => id != null && registry.TryGetValue(id, out var e) && e != null ? e : null;
        public static IEnumerable<string> Ids => registry.Keys;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { registry.Clear(); }

        [SerializeField] private string id = "hint";
        [SerializeField] private HintAudience audience = HintAudience.Personal;
        [SerializeField] private HintFocusMode focus = HintFocusMode.Free;
        [SerializeField] private HintArrivalMode arrival = HintArrivalMode.Flight;
        [Tooltip("Who gets the hint when the scenario calls ServerTrigger(id) without a player.")]
        [SerializeField] private HintRecipientRule recipients = HintRecipientRule.AllConnected;
        [SerializeField] private ulong[] explicitClientIds = Array.Empty<ulong>();
        [SerializeField] private HintRavenRoute route;
        [SerializeField] private string speaker = "Necromancer";
        [SerializeField] private HintLineAuthoring[] lines = Array.Empty<HintLineAuthoring>();
        [Tooltip("Higher first among waiting runs of one player. A running speech is never interrupted.")]
        [SerializeField] private int priority;
        [Tooltip("End the run (raven leaves) when the taught action is reported. Team hints: when all listeners did it.")]
        [SerializeField] private bool endOnTaskDone;
        [SerializeField, Min(1f)] private float maxQueueSeconds = 20f;
        [Header("Linked world elements")]
        [SerializeField] private HintTextLink[] worldTexts = Array.Empty<HintTextLink>();
        [SerializeField] private HintBarrier[] barriersOpenedOnTaskDone = Array.Empty<HintBarrier>();
        [SerializeField] private HintSignalLink[] signals = Array.Empty<HintSignalLink>();
        [Header("Server events (scenario hooks)")]
        [SerializeField] private UnityEvent onRunStarted = new UnityEvent();
        [SerializeField] private UnityEvent onSpeechStarted = new UnityEvent();
        [SerializeField] private UnityEvent onRunEnded = new UnityEvent();
        [SerializeField] private UnityEvent onTaskDone = new UnityEvent();

        public string Id => id;
        public HintAudience Audience => audience;
        public HintRavenRoute Route => route;
        public HintTextLink[] WorldTexts => worldTexts;
        public HintBarrier[] BarriersOpenedOnTaskDone => barriersOpenedOnTaskDone;
        public HintSignalLink[] Signals => signals;
        public UnityEvent OnRunStarted => onRunStarted;
        public UnityEvent OnSpeechStarted => onSpeechStarted;
        public UnityEvent OnRunEnded => onRunEnded;
        public UnityEvent OnTaskDone => onTaskDone;

        private void OnEnable()
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            if (registry.TryGetValue(id, out var other) && other != null && other != this) Debug.LogWarning("[Hints] Duplicate encounter id '" + id + "'.", this);
            registry[id] = this;
            RegisterAudio();
        }
        private void OnDisable() { if (id != null && registry.TryGetValue(id, out var e) && e == this) registry.Remove(id); }

        private string AudioKeyOf(int index) => "enc:" + id + ":" + index;

        private void RegisterAudio()
        {
            for (int i = 0; i < lines.Length; i++) HintAudio.Register(AudioKeyOf(i), lines[i].clip);
        }

        /// <summary>The engine-free definition the server schedules. Clips are registered under generated audio keys on every machine.</summary>
        public HintEncounterDef ToDef()
        {
            RegisterAudio();
            var defLines = new HintLineDef[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                defLines[i] = new HintLineDef { Text = lines[i].text ?? string.Empty, AudioKey = lines[i].clip != null ? AudioKeyOf(i) : null, Seconds = lines[i].seconds, VoiceTempo = lines[i].voiceTempo };
            return new HintEncounterDef
            {
                Id = id, Audience = audience, Focus = focus, Arrival = arrival, Recipients = recipients, ExplicitClients = explicitClientIds ?? Array.Empty<ulong>(),
                RouteId = route != null ? route.Id : null, Speaker = speaker, Lines = defLines, Priority = priority, EndOnTaskDone = endOnTaskDone, MaxQueueSeconds = maxQueueSeconds,
            };
        }

        // ------------------------------------------------------------------ public methods for UnityEvents and triggers

        /// <summary>Starts the hint for its configured recipients (team, or each configured player). Server only.</summary>
        public void Trigger() { HintDirector.Instance?.ServerTrigger(id); }
        /// <summary>Starts a personal run for the host player (client id 0). Handy for a Button/UnityEvent.</summary>
        public void TriggerForHost() { HintDirector.Instance?.ServerTriggerFor(id, 0UL); }
        public void Cancel() { HintDirector.Instance?.ServerCancel(id); }

        internal void FireRunStarted() => Safe(onRunStarted);
        internal void FireSpeechStarted() => Safe(onSpeechStarted);
        internal void FireRunEnded() => Safe(onRunEnded);
        internal void FireTaskDone() => Safe(onTaskDone);
        private void Safe(UnityEvent e) { try { e.Invoke(); } catch (Exception ex) { Debug.LogException(ex, this); } }

        /// <summary>
        /// Creates an encounter. Serialized fields also settable through SerializedObject: id, audience, focus, arrival, recipients, explicitClientIds, route,
        /// speaker, lines (text, clip, seconds), priority, endOnTaskDone, maxQueueSeconds, worldTexts, barriersOpenedOnTaskDone, signals.
        /// </summary>
        public static HintEncounter Create(string encounterId, HintAudience audienceMode, string[] phrases, HintRavenRoute ravenRoute = null,
            HintArrivalMode arrivalMode = HintArrivalMode.Flight, HintFocusMode focusMode = HintFocusMode.Free, Transform parent = null)
        {
            var go = new GameObject("Hint " + encounterId);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            var e = go.AddComponent<HintEncounter>();
            e.id = encounterId; e.audience = audienceMode; e.route = ravenRoute; e.arrival = arrivalMode; e.focus = focusMode;
            e.lines = new HintLineAuthoring[phrases.Length];
            for (int i = 0; i < phrases.Length; i++) e.lines[i] = new HintLineAuthoring { text = phrases[i] };
            go.SetActive(true);
            return e;
        }

        /// <summary>Links used by builders that assemble encounters from code.</summary>
        public void Link(HintTextLink[] texts, HintBarrier[] barriers, HintSignalLink[] signalLinks)
        {
            worldTexts = texts ?? Array.Empty<HintTextLink>();
            barriersOpenedOnTaskDone = barriers ?? Array.Empty<HintBarrier>();
            signals = signalLinks ?? Array.Empty<HintSignalLink>();
        }

        public void Configure(bool endOnDone, int encounterPriority, HintRecipientRule rule)
        { endOnTaskDone = endOnDone; priority = encounterPriority; recipients = rule; }
    }
}
