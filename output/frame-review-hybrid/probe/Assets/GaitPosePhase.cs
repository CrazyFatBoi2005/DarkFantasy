using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Inertializes exceptional planner rephases without delaying ordinary gait travel.</summary>
    public sealed class GaitPosePhase
    {
        private bool initialized;
        private float previousRaw, correction, correctionVelocity;

        public void Clear()
        {
            initialized = false;
            correction = correctionVelocity = 0f;
        }

        public void Reset(float phase)
        {
            initialized = true;
            previousRaw = Mathf.Repeat(phase, 1f);
            correction = correctionVelocity = 0f;
        }

        public float Step(float phase, float deltaTime)
        {
            float raw = Mathf.Repeat(phase, 1f);
            if (!initialized)
            {
                Reset(raw);
                return raw;
            }
            float delta = Mathf.DeltaAngle(previousRaw * 360f, raw * 360f) / 360f;
            previousRaw = raw;
            if (Mathf.Abs(delta) > .12f)
            {
                // Keep the shown phase continuous when an emergency plant changes foot identity.
                correction = Mathf.DeltaAngle(0f, (correction - delta) * 360f) / 360f;
                correctionVelocity = 0f;
            }
            else if (deltaTime > 0f)
            {
                // Normal phase travel passes directly through; only the exceptional offset settles.
                correction = Mathf.SmoothDamp(correction, 0f, ref correctionVelocity,
                    .06f, 4f, deltaTime);
            }
            return Mathf.Repeat(raw + correction, 1f);
        }
    }
}
