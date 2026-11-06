using UnityEngine;
namespace DarkFantasy.Stealth
{
    public enum DetectionStage { Hidden, Suspicious, Detected }

    /// <summary>One observer's memory of one target. Geometry and random rolls are supplied externally.</summary>
    public sealed class DetectionMemory
    {
        public float Meter { get; private set; }
        public DetectionStage Stage { get; private set; }
        public bool Visible { get; private set; }
        public bool Evidence { get; private set; }
        public bool Disadvantage { get; private set; }
        public bool HasLastKnown { get; private set; }
        public Vector3 LastKnown { get; private set; }
        public float NextCheck { get; private set; }
        public int LastNatural { get; private set; }
        public int LastTotal { get; private set; }
        public int LastDifficulty { get; private set; }
        public bool HasCheck { get; private set; }
        private bool previousSneak, previousVisible, concealmentPassed;
        private bool rollValid, observed;

        public bool NeedsCheck(float now, bool visible, bool sneaking)
        {
            return visible && sneaking && Stage != DetectionStage.Detected && (!rollValid || now >= NextCheck);
        }

        public void Observe(bool visible, bool sneaking)
        {
            // Starting already concealed differs from choosing to sneak under observation.
            if (observed && visible && previousVisible && sneaking && !previousSneak) Disadvantage = true;
            if (!visible) Disadvantage = false;
            // Preserve the pending deadline and result across cover; running invalidates concealment.
            if (!sneaking) concealmentPassed = false;
            if (visible && !previousVisible && NextCheck <= 0) rollValid = false;
            Visible = visible;
            observed = true;
            previousVisible = visible;
            previousSneak = sneaking;
        }

        public void RecordCheck(float now, float interval, int natural, int total, int difficulty)
        {
            HasCheck = rollValid = true;
            LastNatural = natural; LastTotal = total; LastDifficulty = difficulty;
            concealmentPassed = total >= difficulty;
            NextCheck = now + Mathf.Clamp(interval, 2f, 3f);
        }

        public void Advance(float dt, bool sneaking, Vector3 position, float fillSeconds, float rate)
        {
            Evidence = Visible && (Stage == DetectionStage.Detected || !sneaking || !concealmentPassed);
            Meter = AdvanceMeter(Meter, Evidence, dt, fillSeconds, rate);
            if (Evidence) { LastKnown = position; HasLastKnown = true; }
            if (Meter >= 1f) Stage = DetectionStage.Detected;
            else if (Meter <= 0f) Stage = DetectionStage.Hidden;
            else if (Stage != DetectionStage.Detected) Stage = DetectionStage.Suspicious;
        }

        public static float AdvanceMeter(float meter, bool evidence, float dt, float fillSeconds, float rate)
        {
            return Mathf.Clamp01(meter + Mathf.Max(0f, dt) * Mathf.Max(.01f, rate)
                / Mathf.Max(.1f, fillSeconds) * (evidence ? 1f : -.5f));
        }

        public static float DetectionRate(int attention, int stealth, float step = .06f)
        {
            return Mathf.Clamp(1f + (attention - stealth) * Mathf.Max(0f, step), .5f, 2f);
        }
    }
}
