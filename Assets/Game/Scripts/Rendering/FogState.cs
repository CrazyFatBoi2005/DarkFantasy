using System;
using UnityEngine;

namespace DarkFantasy.Rendering
{
    [Serializable]
    public struct FogState
    {
        [SerializeField, Range(0f, 1f), Tooltip("Maximum distant fog opacity.")] private float density;
        [SerializeField] private Color color;
        [SerializeField, Min(0f), Tooltip("Clear distance from the camera in metres.")] private float startDistance;
        [SerializeField, Min(.01f), Tooltip("Distance at which maximum density is reached.")] private float endDistance;
        [SerializeField, Range(0f, 24f), Tooltip("Outline diffusion in fixed-canvas pixels.")] private float softness;
        public float Density => density;
        public Color Color => color;
        public float StartDistance => startDistance;
        public float EndDistance => endDistance;
        public float Softness => softness;
        public static FogState Default => new FogState(1f, new Color(.045f,.052f,.065f), 2.5f,8f,10f);
        public FogState(float density, Color color, float start, float end, float softness)
        {
            this.density = density; this.color = color; startDistance = start;
            endDistance = end; this.softness = softness; Validate();
        }
        private static float Finite(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        public void Validate()
        {
            density = Mathf.Clamp01(Finite(density,.98f));
            startDistance = Mathf.Max(0f,Finite(startDistance,2f));
            endDistance = Mathf.Max(startDistance+.01f,Finite(endDistance,14f));
            softness = Mathf.Clamp(Finite(softness,8f),0f,24f);
            color = new Color(Mathf.Clamp01(Finite(color.r,.28f)),Mathf.Clamp01(Finite(color.g,.31f)),
                Mathf.Clamp01(Finite(color.b,.38f)),1f);
        }
        public static FogState Blend(FogState a, FogState b, float t)
        {
            t = Mathf.Clamp01(t);
            return new FogState(Mathf.Lerp(a.density,b.density,t),Color.Lerp(a.color,b.color,t),
                Mathf.Lerp(a.startDistance,b.startDistance,t),Mathf.Lerp(a.endDistance,b.endDistance,t),
                Mathf.Lerp(a.softness,b.softness,t));
        }
        public static float Attenuation(float distance, FogState state)
            => state.density * Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(state.startDistance,state.endDistance,distance));
    }
}
