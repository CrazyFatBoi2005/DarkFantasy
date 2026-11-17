using UnityEngine;

namespace DarkFantasy.Rendering
{
    [DisallowMultipleComponent]
    public sealed class ReadableRenderSettings : MonoBehaviour
    {
        [Header("World image")]
        [SerializeField, Min(64)] private int lines = 224;
        [SerializeField] private ReadablePixelCanvas.Framing framing;
        [SerializeField] private bool integerScale;
        [SerializeField, Range(0, 3)] private float grain = .85f;
        [SerializeField, Range(0, 1)] private float paletteStrength = .7f;
        [SerializeField, Range(0, 1)] private float warmLightPreservation = 1f;
        [SerializeField] private Shader presentation;

        [Header("Dithering")]
        [SerializeField] private bool disableDithering;
        [SerializeField, Range(0, 1)] private float ditherStrength = 1f;
        [SerializeField, Range(8, 96)] private int ditherSteps = 28;

        public int Lines => lines;
        public ReadablePixelCanvas.Framing Framing => framing;
        public bool IntegerScale => integerScale;
        public float Grain => grain;
        public float PaletteStrength => paletteStrength;
        public float WarmLightPreservation => warmLightPreservation;
        public Shader Presentation => presentation;
        public Vector4 Dither => ReadablePixelCanvas.ResolveDither(disableDithering, ditherStrength, ditherSteps);
    }
}
