using UnityEngine;

namespace DarkFantasy.Feedback
{
    /// <summary>
    /// Applies the shake on top of the head camera's own pose. The head camera writes the camera pose every frame (order
    /// 150); this runs after it and adds a short thud: a quick dip and a small tilt that decay in about a third of a second.
    /// If nothing rewrote the camera since the last shaken frame, the previous offset is removed first, so offsets never pile up.
    /// </summary>
    [DefaultExecutionOrder(170), DisallowMultipleComponent]
    public sealed class CameraShakeReceiver : MonoBehaviour
    {
        [SerializeField, Range(0f, 4f)] private float maxPitchDegrees = 1.6f;
        [SerializeField, Range(0f, 4f)] private float maxRollDegrees = 1.0f;
        [SerializeField, Range(0f, .1f)] private float maxDipMeters = .025f;
        [SerializeField, Min(.05f)] private float decaySeconds = .35f;

        private float trauma, seed;
        private bool applied;
        private Vector3 basePosition, shakenPosition;
        private Quaternion baseRotation, shakenRotation;

        public float Trauma => trauma;

        private void Awake() => seed = Random.value * 100f;

        public void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        private void LateUpdate()
        {
            var t = transform;
            if (applied && t.position == shakenPosition && t.rotation == shakenRotation)
                t.SetPositionAndRotation(basePosition, baseRotation);
            applied = false;
            if (trauma <= 0f) return;
            trauma = Mathf.MoveTowards(trauma, 0f, Time.deltaTime / decaySeconds);
            float k = trauma * trauma;
            float time = Time.time * 22f;
            float pitch = (Mathf.PerlinNoise(seed, time) * 2f - 1f) * maxPitchDegrees * k;
            float roll = (Mathf.PerlinNoise(seed + 7f, time) * 2f - 1f) * maxRollDegrees * k;
            basePosition = t.position; baseRotation = t.rotation;
            t.SetPositionAndRotation(basePosition + Vector3.down * maxDipMeters * k, baseRotation * Quaternion.Euler(pitch, 0f, roll));
            shakenPosition = t.position; shakenRotation = t.rotation;
            applied = true;
        }
    }
}
