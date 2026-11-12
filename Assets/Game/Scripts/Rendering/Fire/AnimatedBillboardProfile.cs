using UnityEngine;

namespace DarkFantasy.Rendering
{
    public enum BillboardRenderingMode { WorldIntegrated = 0, AfterPostProcessing = 1 }

    [CreateAssetMenu(menuName = "Dark Fantasy/Animated Billboard Profile")]
    public sealed class AnimatedBillboardProfile : ScriptableObject
    {
        [Header("Photographic flipbook")]
        [SerializeField] private Texture2D atlas;
        [SerializeField] private Shader billboardShader;
        [SerializeField, Min(1)] private int columns = 4;
        [SerializeField, Min(1)] private int rows = 4;
        [SerializeField, Min(.01f)] private float framesPerSecond = 12;
        [SerializeField] private bool loop = true;
        [SerializeField, Tooltip("Blend adjacent photographs, including the final-to-first loop boundary.")] private bool interpolateFrames = true;
        [Header("Experimental A/B rendering")]
        [SerializeField, Tooltip("WorldIntegrated uses normal world rendering. AfterPostProcessing draws at world-canvas resolution, preserving world depth.")] private BillboardRenderingMode renderingMode;
        [Header("Appearance")]
        [SerializeField] private Vector2 size = new Vector2(.08f, .12f);
        [SerializeField, Range(0f, 1f), Tooltip("Vertical position of the source/wick inside the full sprite cell.")] private float basePivot = .08f;
        [SerializeField, ColorUsage(true, true)] private Color tint = Color.white;
        [SerializeField, Range(0f, 1f), Tooltip("0 preserves photographic colours; 1 recolours luminance while retaining a pale hot core.")] private float colorization;
        [SerializeField, Range(0f, .5f), Tooltip("Removes near-transparent generated atlas specks, not opaque world occluders.")] private float alphaThreshold = .12f;
        [Header("Own distance attenuation")]
        [SerializeField, Min(0)] private float fogStart = 3;
        [SerializeField, Min(.01f)] private float fogEnd = 8;
        public BillboardRenderingMode RenderingMode => renderingMode;
        public Texture2D Atlas => atlas;
        public Shader BillboardShader => billboardShader;
        public int Columns => Mathf.Max(1, columns);
        public int Rows => Mathf.Max(1, rows);
        public float FramesPerSecond => Mathf.Max(.01f, framesPerSecond);
        public bool Loop => loop;
        public bool InterpolateFrames => interpolateFrames;
        public Vector2 Size => new Vector2(Mathf.Max(.001f, size.x), Mathf.Max(.001f, size.y));
        public float BasePivot => Mathf.Clamp01(basePivot);
        public Color Tint => tint;
        public float Colorization => Mathf.Clamp01(colorization);
        public float AlphaThreshold => Mathf.Clamp(alphaThreshold, 0, .5f);
        public float FogStart => Mathf.Max(0, fogStart);
        public float FogEnd => Mathf.Max(FogStart + .01f, fogEnd);
    }
}
