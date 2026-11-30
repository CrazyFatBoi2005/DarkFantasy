using DarkFantasy.Net;
using DarkFantasy.Rendering;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Presentation for the local viewer. Never advances an obstacle or changes the Watcher's vision.</summary>
    [DisallowMultipleComponent]
    public sealed class CastleRouteFlame : MonoBehaviour
    {
        [SerializeField] private Fire flame;
        [SerializeField] private Light pool;
        [SerializeField] private AudioSource ignition;
        [SerializeField, Min(.1f)] private float revealRadius = 5f;
        [SerializeField] private Vector3 revealOffset;

        private const float ExitPadding = 1.15f;
        private const float StrikeTime = .4f;
        private bool nearby;
        private float brightness;
        private float litFor;
        private float steadyIntensity;
        private float phase;

        private void Awake()
        {
            steadyIntensity = pool.intensity;
            phase = Random.Range(0f, 100f);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            var viewer = NetPlayer.Local;
            bool reveal = viewer != null && Contains(viewer.transform.position, nearby);
            if (reveal && !nearby)
            {
                litFor = 0f;
                flame.gameObject.SetActive(true);
                flame.Ignite();
                if (ignition.clip != null && !ignition.isPlaying)
                    ignition.Play();
            }
            nearby = reveal;

            if (!nearby && brightness <= 0f) return;

            litFor += dt;
            brightness = Mathf.MoveTowards(brightness, nearby ? 1f : 0f, dt * (nearby ? 12f : 1.9f));
            if (brightness <= 0f)
            {
                pool.enabled = false;
                flame.gameObject.SetActive(false);
                return;
            }

            float flare = nearby ? Mathf.Clamp01(1f - litFor / StrikeTime) * .38f : 0f;
            float flicker = (Mathf.PerlinNoise(Time.time * 4.7f, phase) - .5f) * .18f;
            pool.intensity = steadyIntensity * brightness * (1f + flare + flicker);
            pool.enabled = true;
        }

        private bool Contains(Vector3 viewerPosition, bool wasNearby)
        {
            Vector3 delta = viewerPosition - transform.TransformPoint(revealOffset);
            float radius = revealRadius + (wasNearby ? ExitPadding : 0f);
            return delta.y >= -1.3f && delta.y <= 2.4f
                && delta.x * delta.x + delta.z * delta.z <= radius * radius;
        }

        private void OnDisable()
        {
            nearby = false;
            brightness = 0f;
            pool.enabled = false;
            flame.gameObject.SetActive(false);
            ignition.Stop();
        }
    }
}
