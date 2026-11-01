using UnityEngine;

namespace DarkFantasy.Items
{
    public readonly struct ThrowLaunch
    {
        public readonly Vector3 Origin;
        public readonly Vector3 Velocity;
        public readonly Vector3 Gravity;
        public readonly float Damping;
        public readonly float Radius;

        public ThrowLaunch(Vector3 origin, Vector3 velocity, Vector3 gravity, float damping, float radius)
        {
            Origin = origin;
            Velocity = velocity;
            Gravity = gravity;
            Damping = Mathf.Max(0f, damping);
            Radius = Mathf.Max(.01f, radius);
        }
    }

    public static class ThrowMath
    {
        /// <summary>Normalised sin(x)+1, starting at zero, with a configurable cycle length.</summary>
        public static float PowerFraction(float seconds, float period)
        {
            float phase = Mathf.Repeat(Mathf.Max(0f, seconds), Mathf.Max(.05f, period))
                / Mathf.Max(.05f, period) * (2f * Mathf.PI) - Mathf.PI * .5f;
            return Mathf.Clamp01((Mathf.Sin(phase) + 1f) * .5f);
        }

        /// <summary>Semi-implicit physics step, including the body's linear damping.</summary>
        public static void Step(ref Vector3 position, ref Vector3 velocity,
            Vector3 gravity, float damping, float dt)
        {
            velocity = (velocity + gravity * dt) * Mathf.Max(0f, 1f - damping * dt);
            position += velocity * dt;
        }
    }
}
