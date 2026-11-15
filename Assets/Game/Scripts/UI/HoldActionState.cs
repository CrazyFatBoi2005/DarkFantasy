using UnityEngine;

namespace DarkFantasy.UI
{
    public readonly struct HoldActionState
    {
        public readonly int Id, Priority;
        public readonly bool Visible, Ready, Active, Completed;
        public readonly float Progress;

        public HoldActionState(int id, int priority, bool ready, bool active = false,
            float progress = 0f, bool completed = false)
        {
            Id = id; Priority = priority; Visible = true; Ready = ready;
            Active = active; Completed = completed;
            Progress = float.IsNaN(progress) ? 0f : Mathf.Clamp01(progress);
        }
    }

    public interface IHoldActionSource
    {
        HoldActionState SampleHoldAction();
    }

    // Presentation has no action clock: only the action can report earned progress.
    public sealed class HoldActionPresentation
    {
        private float successRemaining;
        private int completedId;
        private bool completedLastSample;
        public HoldActionState State { get; private set; }

        public void Reset()
        {
            State = default;
            successRemaining = 0f;
            completedLastSample = false;
        }

        public void Tick(HoldActionState sample, float deltaTime, float successSeconds)
        {
            bool newSuccess = sample.Visible && sample.Completed &&
                (!completedLastSample || sample.Id != completedId);
            completedLastSample = sample.Visible && sample.Completed;
            if (newSuccess)
            {
                completedId = sample.Id;
                successRemaining = Mathf.Max(0f, successSeconds);
                State = new HoldActionState(sample.Id, sample.Priority, true, false, 1f, true);
                return;
            }
            if (successRemaining > 0f)
            {
                successRemaining = Mathf.Max(0f, successRemaining - Mathf.Max(0f, deltaTime));
                if (successRemaining > 0f) return;
            }
            State = sample.Visible && !sample.Completed
                ? new HoldActionState(sample.Id, sample.Priority, sample.Ready, sample.Active,
                    sample.Active ? sample.Progress : 0f)
                : default;
        }

        public static HoldActionState Prefer(HoldActionState current, HoldActionState candidate)
        {
            if (!candidate.Visible) return current;
            if (!current.Visible) return candidate;
            bool currentRunning = current.Active || current.Completed;
            bool candidateRunning = candidate.Active || candidate.Completed;
            if (currentRunning != candidateRunning) return candidateRunning ? candidate : current;
            return candidate.Priority > current.Priority ? candidate : current;
        }
    }
}
