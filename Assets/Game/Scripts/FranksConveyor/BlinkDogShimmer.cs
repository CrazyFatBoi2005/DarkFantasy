using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent]
    public sealed class BlinkDogShimmer : MonoBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        public static readonly Color RestEmission = new(.004f, .004f, .004f, 1f);

        [SerializeField] private SkinnedMeshRenderer[] coatRenderers;

        [Header("Shimmer")]
        [Tooltip("Delay after the dog becomes visible, so the inspector can catch the first shimmer.")]
        [SerializeField, Min(0f)] private float firstPulseDelay = .55f;
        [SerializeField, Min(1f)] private float repeatSeconds = 2.8f;
        [SerializeField, Range(.15f, .68f)] private float pulseSeconds = .48f;
        [Tooltip("Maximum coat emission, modulated by the existing coat atlas.")]
        [SerializeField] private Color peakEmission = new(.44f, .57f, .69f, 1f);

        private MaterialPropertyBlock properties;
        private double visibleSince;
        private bool pulsing;

        public void Bind(SkinnedMeshRenderer[] renderers) => coatRenderers = renderers;

        private void OnEnable() => visibleSince = Time.timeAsDouble;

        private void LateUpdate()
        {
            double elapsed = Time.timeAsDouble - visibleSince - firstPulseDelay;
            double age = elapsed % repeatSeconds;
            if (elapsed < 0d || age >= pulseSeconds)
            {
                ClearPulse();
                return;
            }

            // Two soft peaks make the short shimmer legible while the coat stays opaque.
            float phase = (float)age / pulseSeconds;
            float wave = Mathf.Sin(2f * Mathf.PI * phase);
            float strength = wave * wave * Mathf.Lerp(1f, .56f, phase);
            ApplyEmission(Color.Lerp(RestEmission, peakEmission, strength));
            pulsing = true;
        }

        private void OnDisable() => ClearPulse();

        private void ClearPulse()
        {
            if (!pulsing) return;
            ApplyEmission(RestEmission);
            pulsing = false;
        }

        private void ApplyEmission(Color color)
        {
            if (coatRenderers == null) return;
            properties ??= new MaterialPropertyBlock();
            foreach (var coat in coatRenderers)
            {
                if (!coat) continue;
                coat.GetPropertyBlock(properties);
                properties.SetColor(EmissionColor, color);
                coat.SetPropertyBlock(properties);
            }
        }
    }
}
