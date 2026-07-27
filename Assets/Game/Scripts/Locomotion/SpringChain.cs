using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Angular spring-dampers on the bones that are meant to lag: arms, head, chest. This is where
    /// the jump comes from — the pelvis accelerates upward, the pendulum falls behind, and the arms
    /// drop without one line of jump-specific code.
    ///
    /// Integration runs on a fixed 120 Hz substep, not Time.deltaTime. Integrating at the display
    /// rate makes the same stiffness feel different at 60 and 144 fps, which is only ever noticed
    /// on somebody else's monitor.
    /// </summary>
    public class SpringChain
    {
        private const float SubstepHz = 120f;
        private const float Substep = 1f / SubstepHz;
        private const float MaxCatchUp = 0.25f;

        [System.Serializable]
        public struct BoneSpring
        {
            public Transform Bone;
            public float Stiffness;
            public float Damping;

            /// <summary>Degrees of swing per 1 m/s^2 of drive. A factor, not a length, so it does
            /// not need rescaling with the rig.</summary>
            public float DegreesPerAcceleration;

            public float MaxDegrees;

            /// <summary>Local axis the bone swings about.</summary>
            public Vector3 SwingAxis;
        }

        private float[] angle;
        private float[] velocity;
        private Quaternion[] baseRotation;
        private float accumulator;

        /// <summary>
        /// Captures each bone's rest rotation. Call once, before anything has posed the rig — the
        /// springs are written as an offset from these, never accumulated onto the previous frame.
        /// </summary>
        public void Bind(BoneSpring[] springs)
        {
            int n = springs != null ? springs.Length : 0;
            angle = new float[n];
            velocity = new float[n];
            baseRotation = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                baseRotation[i] = springs[i].Bone != null ? springs[i].Bone.localRotation : Quaternion.identity;
            }

            accumulator = 0f;
        }

        /// <summary>Zeroes the stored motion without re-reading the rest pose. Used when the rig
        /// comes back from a full-body clip, where the accumulated velocities describe a pose that
        /// no longer exists.</summary>
        public void ResetMotion()
        {
            if (velocity == null)
            {
                return;
            }

            for (int i = 0; i < velocity.Length; i++)
            {
                velocity[i] = 0f;
                angle[i] = 0f;
            }
        }

        /// <summary>
        /// <paramref name="advance"/> false holds the current angles — the pose clock is between
        /// ticks — while still writing them, so the bones stay where the last tick put them.
        /// </summary>
        public void Tick(float deltaTime, BoneSpring[] springs, Vector3 acceleration, float weight, bool advance)
        {
            if (springs == null || springs.Length == 0)
            {
                return;
            }

            if (angle == null || angle.Length != springs.Length)
            {
                Bind(springs);
            }

            if (advance)
            {
                accumulator += Mathf.Min(deltaTime, MaxCatchUp);
                while (accumulator >= Substep)
                {
                    accumulator -= Substep;
                    Integrate(springs, acceleration);
                }
            }

            for (int i = 0; i < springs.Length; i++)
            {
                Transform bone = springs[i].Bone;
                if (bone == null)
                {
                    continue;
                }

                Vector3 axis = springs[i].SwingAxis.sqrMagnitude < 1e-8f
                    ? Vector3.right
                    : springs[i].SwingAxis.normalized;

                // From the captured base, never from the bone's current rotation: with no
                // AnimatorController driving these bones nothing resets them between frames, and a
                // relative write would integrate its own output until it clamped.
                bone.localRotation = baseRotation[i] * Quaternion.AngleAxis(angle[i] * weight, axis);
            }
        }

        private void Integrate(BoneSpring[] springs, Vector3 acceleration)
        {
            for (int i = 0; i < springs.Length; i++)
            {
                Transform bone = springs[i].Bone;
                if (bone == null)
                {
                    continue;
                }

                Vector3 axisWorld = bone.TransformDirection(
                    springs[i].SwingAxis.sqrMagnitude < 1e-8f ? Vector3.right : springs[i].SwingAxis.normalized);
                float drive = Vector3.Dot(acceleration, Vector3.Cross(axisWorld, bone.up));
                float target = Mathf.Clamp(
                    drive * springs[i].DegreesPerAcceleration, -springs[i].MaxDegrees, springs[i].MaxDegrees);

                velocity[i] += (-springs[i].Stiffness * (angle[i] - target) - springs[i].Damping * velocity[i]) * Substep;
                angle[i] += velocity[i] * Substep;
                angle[i] = Mathf.Clamp(angle[i], -springs[i].MaxDegrees, springs[i].MaxDegrees);
            }
        }
    }
}
