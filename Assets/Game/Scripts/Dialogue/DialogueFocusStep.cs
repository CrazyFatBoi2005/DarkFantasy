using System;
using DarkFantasy.EventFocus;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Event Focus adapter (spec section 10). Put it on the object that carries the <see cref="EventFocusSequence"/> and wire:
    /// the step that should run a conversation uses wait mode Signal, and its <c>On Enter (string)</c> calls
    /// <see cref="BeginDialogue"/> (dynamic string). When the conversation ends normally the adapter completes that step
    /// with the token it captured, <c>CompleteStep(token)</c>, so a late answer of an older event can never skip a new
    /// step. In every other case the dialogue and the sequence are cancelled together, and nothing is voted for anybody:
    /// <list type="bullet">
    /// <item>the sequence ends or moves on without us (its Safety Timeout, <c>Cancel</c>, another event replacing it, the source being disabled);</item>
    /// <item>the optional <see cref="MaxSeconds"/> of the adapter runs out;</item>
    /// <item>a participant disconnects, dies or cancels (the dialogue ended as Cancelled);</item>
    /// <item>a higher-priority event calls <see cref="InterruptDialogue"/> or <see cref="InterruptAll"/>.</item>
    /// </list>
    /// It controls no camera: the focus itself stays entirely with <see cref="EventFocusSource"/>. It runs on the event
    /// authority (the server); on other machines it does nothing. Set the Safety Timeout of the focus source to cover the
    /// longest expected conversation; when it expires the conversation is cancelled, it never picks an answer.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EventFocusSequence))]
    public sealed class DialogueFocusStep : MonoBehaviour
    {
        [SerializeField, Tooltip("The conversation this step runs.")] private DialogueSource source;
        [SerializeField, Min(0f), Tooltip("Optional hard limit in real seconds for the whole conversation. Zero means none. Expiry cancels, it never votes.")] private float maxSeconds;

        private EventFocusSequence sequence;
        private DialogueSource watched;
        private string token;
        private double startedAt;

        /// <summary>Client that starts the conversation (its position and team decide whether it may start). Default: the host.</summary>
        public ulong Initiator { get; set; }
        /// <summary>The captured step token while a conversation of this adapter runs, otherwise null.</summary>
        public string ActiveToken => token;
        /// <summary>Why the last start was refused (for example "Соберите всю команду…"); null when it was not.</summary>
        public string LastRefusal { get; private set; }
        /// <summary>Raised with the readable reason when the dialogue could not start; the sequence is cancelled right after.</summary>
        public event Action<string> Refused;

        public DialogueSource Source { get => source; set => source = value; }
        public float MaxSeconds { get => maxSeconds; set => maxSeconds = Mathf.Max(0f, value); }

        private void Awake() { sequence = GetComponent<EventFocusSequence>(); }
        private void OnDisable() { Abandon(DialogueTexts.FocusInterrupted, cancelSequence: false); }

        /// <summary>Wire to <c>FocusEventStep.OnEnter</c> (dynamic string). Starts the conversation and remembers the step token.</summary>
        public void BeginDialogue(string stepToken)
        {
            if (sequence == null) sequence = GetComponent<EventFocusSequence>();
            Abandon(DialogueTexts.FocusInterrupted, cancelSequence: false); // a new step replaces an older conversation of ours
            LastRefusal = null;
            var director = DialogueDirector.Instance;
            if (string.IsNullOrEmpty(stepToken) || source == null) { Refuse(DialogueTexts.NoDialogue); return; }
            if (director == null || !director.IsSpawned || !director.IsServer) { Refuse(DialogueTexts.NoDialogue); return; }
            token = stepToken; startedAt = Time.realtimeSinceStartupAsDouble;
            watched = source; watched.Completed += OnCompleted;
            if (director.TryStart(Initiator, source, out string refusal)) return;
            Unwatch(); token = null;
            Refuse(refusal ?? DialogueTexts.NoDialogue);
        }

        /// <summary>Wire to the sequence's <c>On Cancelled</c> (also done automatically by polling). Ends the conversation without a result.</summary>
        public void CancelDialogue() => Abandon(DialogueTexts.FocusInterrupted, cancelSequence: false);

        /// <summary>For a higher-priority event: cancels this adapter's conversation and its sequence. True when one was running.</summary>
        public bool InterruptDialogue()
        {
            if (token == null) return false;
            Abandon(DialogueTexts.FocusInterrupted, cancelSequence: true);
            return true;
        }

        /// <summary>Server only. Cancels every running dialogue, for example when a higher-priority focus event starts. Returns the number cancelled.</summary>
        public static int InterruptAll(string notice = null)
        {
            var director = DialogueDirector.Instance;
            return director != null && director.IsServer ? director.CancelAll(notice ?? DialogueTexts.FocusInterrupted) : 0;
        }

        private void Update()
        {
            if (token == null) return;
            // The sequence is no longer on our step: it was cancelled, timed out or replaced. Whatever voting is open ends with it.
            if (sequence == null || !sequence.IsRunning || sequence.StepToken != token) { Abandon(DialogueTexts.FocusInterrupted, cancelSequence: false); return; }
            if (maxSeconds > 0f && Time.realtimeSinceStartupAsDouble - startedAt >= maxSeconds)
                Abandon(DialogueTexts.TimedOut, cancelSequence: true);
        }

        private void OnCompleted(DialogueCompletion completion)
        {
            if (token == null) return;
            string captured = token;
            Unwatch(); token = null;
            if (completion.Reason == DialogueEndReason.Completed) sequence.CompleteStep(captured);
            else if (sequence != null && sequence.IsRunning && sequence.StepToken == captured) sequence.Cancel();
        }

        private void Abandon(string notice, bool cancelSequence)
        {
            if (token == null) return;
            string captured = token;
            Unwatch(); token = null; // cleared first: the Completed event raised by the cancel must not look like success
            var director = DialogueDirector.Instance;
            if (director != null && director.IsServer && source != null) director.CancelSource(source.SourceId, notice);
            if (cancelSequence && sequence != null && sequence.IsRunning && sequence.StepToken == captured) sequence.Cancel();
        }

        private void Refuse(string reason)
        {
            LastRefusal = reason;
            Debug.LogWarning("[DarkFantasy] Dialogue step did not start: " + reason, this);
            Refused?.Invoke(reason);
            if (sequence != null && sequence.IsRunning) sequence.Cancel(); // nothing can complete this step, so the event does not hang
        }

        private void Unwatch() { if (watched != null) watched.Completed -= OnCompleted; watched = null; }
    }
}
