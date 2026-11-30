using System;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.EventFocus
{
    public enum FocusStepWait { Duration, Signal }

    [Serializable]
    public sealed class FocusEventStep
    {
        [SerializeField] private string label = "Step";
        [SerializeField] private FocusStepWait wait;
        [SerializeField, Min(0f)] private float seconds = 1f;
        [Header("Optional sound")]
        [SerializeField] private AudioClip sound;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [Tooltip("Pass this step token to CompleteStep when the dialogue/animation has finished.")]
        [SerializeField] private UnityEvent<string> onEnter = new UnityEvent<string>();
        [SerializeField] private UnityEvent onExit = new UnityEvent();
        public string Label => label;
        public FocusStepWait Wait => wait;
        public float Seconds => float.IsFinite(seconds) ? Mathf.Max(0f, seconds) : 0f;
        public AudioClip Sound => sound;
        public float Volume => volume;
        public UnityEvent<string> OnEnter => onEnter;
        public UnityEvent OnExit => onExit;
    }

    // Runs on the event authority; network dialogue/audio presentation belongs to its own adapter.
    [DisallowMultipleComponent, RequireComponent(typeof(EventFocusSource))]
    public sealed class EventFocusSequence : MonoBehaviour
    {
        [Header("Steps")]
        [SerializeField] private FocusEventStep[] steps = Array.Empty<FocusEventStep>();
        [Tooltip("Optional dedicated source. Configure spatial blend/mixer here; this sequence stops its sound on exit.")]
        [SerializeField] private AudioSource stepAudio;
        [Header("Lifecycle")]
        [SerializeField] private UnityEvent onFinished = new UnityEvent();
        [SerializeField] private UnityEvent onCancelled = new UnityEvent();
        private EventFocusSource source;
        private string eventId;
        private int index = -1;
        private double enteredAt;
        private bool signalled;
        public bool IsRunning => eventId != null;
        public int StepIndex => index;
        public string StepToken { get; private set; }
        public string StepLabel => IsRunning && index >= 0 && index < steps.Length && steps[index] != null ? steps[index].Label : "";

        private void Awake() { source = GetComponent<EventFocusSource>(); }
        private void OnEnable()
        {
            if (source == null) source = GetComponent<EventFocusSource>();
            source.Ended += SourceEnded;
        }
        private void OnDisable() { Cancel(); if (source != null) source.Ended -= SourceEnded; }
        public void Begin() { BeginFor(0); }
        public bool BeginFor(ulong initiator)
        {
            if (!isActiveAndEnabled || steps == null || steps.Length == 0) return false;
            Cancel();
            eventId = source.Begin(initiator);
            if (eventId == null) return false;
            Enter(0);
            return IsRunning;
        }
        public bool CompleteStep(string token)
        {
            if (!IsRunning || token != StepToken || signalled) return false;
            signalled = true;
            return true;
        }
        // Convenient UnityEvent/button binding. Async dialogue should use its captured token instead.
        public void Advance() { CompleteStep(StepToken); }
        public static bool CanAdvance(FocusStepWait wait, double elapsed, float seconds, bool signalled)
            => wait == FocusStepWait.Signal ? signalled : elapsed >= seconds;
        private void Update()
        {
            if (!IsRunning) return;
            if (steps == null || index < 0 || index >= steps.Length) { Cancel(); return; }
            var step = steps[index];
            if (step != null && !CanAdvance(step.Wait, Time.realtimeSinceStartupAsDouble - enteredAt, step.Seconds, signalled)) return;
            string previous = StepToken;
            if (stepAudio != null) stepAudio.Stop();
            try { step?.OnExit.Invoke(); }
            catch { Cancel(); throw; }
            // User callbacks may cancel or start another event; never advance that replacement.
            if (!IsRunning || StepToken != previous) return;
            if (index + 1 < steps.Length) Enter(index + 1);
            else
            {
                string completed = eventId;
                ResetState();
                if (source.ActiveEventId == completed) source.Complete();
                onFinished.Invoke();
            }
        }
        private void Enter(int next)
        {
            index = next; signalled = false;
            StepToken = eventId + ":" + index;
            enteredAt = Time.realtimeSinceStartupAsDouble;
            var step = steps[index];
            if (step == null) return;
            if (step.Sound != null)
            {
                if (stepAudio == null)
                {
                    stepAudio = gameObject.AddComponent<AudioSource>(); stepAudio.playOnAwake = false;
                    DarkFantasy.Audio.GameAudioSettings.RouteSfx(stepAudio);
                }
                stepAudio.clip = step.Sound; stepAudio.volume = step.Volume;
                if (Application.isPlaying) stepAudio.Play();
            }
            try { step.OnEnter.Invoke(StepToken); }
            catch { Cancel(); throw; }
        }
        public void Cancel()
        {
            if (!IsRunning) return;
            string cancelled = eventId;
            ResetState();
            if (source != null && source.ActiveEventId == cancelled) source.Complete();
            onCancelled.Invoke();
        }
        private void SourceEnded(string ended)
        {
            if (eventId != ended) return;
            ResetState(); onCancelled.Invoke();
        }
        private void ResetState()
        {
            eventId = null; StepToken = null; index = -1; signalled = false;
            if (stepAudio != null) stepAudio.Stop();
        }
    }
}
