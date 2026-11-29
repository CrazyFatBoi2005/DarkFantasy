using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Feedback
{
    /// <summary>
    /// Shakes the local player's first-person camera when something heavy happens nearby, scaled by distance. A step of
    /// Frank one metre away jolts the view; at the far edge it fades to nothing. Pure falloff maths is public so it can be
    /// tested and tuned without a scene. Values are playtest hypotheses.
    /// </summary>
    public static class CameraShake
    {
        /// <summary>Full strength inside this distance (metres).</summary>
        public const float Near = 2.5f;
        /// <summary>No shake beyond this distance (metres).</summary>
        public const float Far = 24f;

        /// <summary>1 at <see cref="Near"/> and closer, 0 at <see cref="Far"/> and beyond, a smooth curve between.</summary>
        public static float Falloff(float distance)
        {
            if (distance <= Near) return 1f;
            if (distance >= Far) return 0f;
            float t = (distance - Near) / (Far - Near);
            float s = 1f - t;
            return s * s * (3f - 2f * s);
        }

        /// <summary>A jolt of <paramref name="strength"/> (0..1 at the source) felt by every first-person camera, weakened by its distance.</summary>
        public static void Impulse(Vector3 source, float strength, Camera excluded = null)
        {
            if (strength <= 0f) return;
            foreach (var head in Object.FindObjectsByType<PlayerHeadCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var camera = head.GetComponent<Camera>();
                if (camera == null || camera == excluded || !camera.enabled) continue;
                Impulse(camera, strength * Falloff(Vector3.Distance(camera.transform.position, source)));
            }
        }

        /// <summary>A jolt for one camera, independent of its distance from the hit.</summary>
        public static void Impulse(Camera camera, float strength)
        {
            if (!camera || !camera.isActiveAndEnabled || strength <= .001f) return;
            var receiver = camera.GetComponent<CameraShakeReceiver>();
            if (!receiver) receiver = camera.gameObject.AddComponent<CameraShakeReceiver>();
            receiver.Add(strength);
        }
    }
}
