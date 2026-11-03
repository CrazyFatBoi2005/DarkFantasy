using System;
using UnityEngine;

namespace AsciiRenderer
{
    [Serializable]
    public sealed class AsciiSettings
    {
        public const int GlyphCount = 10;

        public bool enabled = true;
        [Tooltip("Render the world on a fixed-height canvas; interface remains at display resolution.")]
        public bool fixedCanvas;
        [Range(360, 2160)] public int canvasHeight = 1080;
        [Range(0f, 1f)] public float styleStrength = 1f;
        [Tooltip("Cold distance haze after ASCII. World hints attenuate without revealing original albedo.")]
        [Range(0f, 1f)] public float coldFogStrength;
        [Tooltip("Depth-aware softening after ASCII, in fixed-canvas pixels. Zero disables diffusion.")]
        [Range(0f,16f)] public float coldFogSoftness = 8f;
        [Min(0f)] public float coldFogStart = 2f;
        [Min(0.01f)] public float coldFogEnd = 14f;
        public Color coldFogColor = new Color(0.28f, 0.31f, 0.38f, 1f);
        // Upper bound follows the widest common display: one glyph cell per pixel column.
        [Range(16, 1920)] public int columns = 64;
        [Min(0.01f)] public float glyphAspectRatio = 0.58f;
        [Range(0.05f, 4f)] public float gamma = 0.65f;
        [Range(0.1f, 8f)] public float lumaExposure = 1.2f;
        [Range(-9, 9)] public int characterOffset;
        [Range(0, GlyphCount - 1)] public int minimumGlyphIndex = 1;
        [Range(0f, 1f)] public float localContrastStrength = 0.2f;
        [Min(0f)] public float colorGain = 2f;
        [Min(0f)] public float colorLift = 0.12f;
        public Color backgroundColor = new(0.0235f, 0.0627f, 0.0941f, 1f);
        public bool preserveSourceColor = true;
        public Color glyphColor = new(0.88f, 0.95f, 0.90f, 1f);
        [Range(0f, 1f)] public float glyphAlpha = 1f;
        [Range(0f, 1f)] public float backgroundOpacity = 1f;
        [Range(0f, 1f)] public float blackPoint;
        [Range(0.001f, 0.5f)] public float blackKnee = 0.05f;
        [Tooltip("Tiles in the atlas: ramp glyphs first, then the directional strokes.")]
        [Range(2, 64)] public int glyphCount = GlyphCount;
        [Tooltip("How many leading tiles form the luminance ramp. The rest are directional.")]
        [Range(2, 64)] public int rampCount = GlyphCount;
        [Tooltip("Edges from normals and depth become directional glyphs. 0 disables the pass.")]
        [Range(0f, 1f)] public float edgeSensitivity;
        [Tooltip("Metres at which the alphabet shrinks and tone drops. 0 disables depth fade.")]
        [Min(0f)] public float depthFadeDistance;
        [Tooltip("Stable per-cell threshold offset that breaks banding on grazing surfaces.")]
        [Range(0f, 0.5f)] public float ditherStrength;
        [Tooltip("Index of the first '?' tile. 0 with questionCount 0 disables the unknown pass.")]
        [Range(0, 63)] public int questionBase;
        [Tooltip("How many '?' weights follow questionBase. 0 disables unknown rendering.")]
        [Range(0, 8)] public int questionCount;
        [Tooltip("Size of one '?' cell in object-space units. The lattice rides the surface, so the "
                 + "marks keep their place on the prop instead of sliding with the camera.")]
        [Min(0.01f)] public float unknownCellSizeOS = 0.25f;
        [Tooltip("Tiling '?' checkerboard. Mipmaps handle the change of scale, so the marks do not "
                 + "re-tile when the camera approaches.")]
        public Texture2D unknownPattern;
        [Tooltip("Colour of '?' glyphs. Deliberately independent of albedo, lighting and shadow.")]
        public Color unknownColor = Color.white;
        [Tooltip("Share of unknown cells that carry a '?'. Below 1 the marks read one by one.")]
        [Range(0.05f, 1f)] public float unknownDensity = 1f;
        [Tooltip("Empty share of each atlas slot. Must match the atlas, or glyphs bleed into each other.")]
        [Range(0f, 0.3f)] public float glyphGutter;

        public void Validate()
        {
            if (!IsFinite(glyphAspectRatio)) glyphAspectRatio = 0.58f;
            if (!IsFinite(gamma)) gamma = 0.65f;
            if (!IsFinite(lumaExposure)) lumaExposure = 1.2f;
            if (!IsFinite(localContrastStrength)) localContrastStrength = 0.2f;
            if (!IsFinite(colorGain)) colorGain = 2f;
            if (!IsFinite(colorLift)) colorLift = 0.12f;
            if (!IsFinite(glyphAlpha)) glyphAlpha = 1f;
            if (!IsFinite(backgroundOpacity)) backgroundOpacity = 1f;
            if (!IsFinite(blackPoint)) blackPoint = 0f;
            if (!IsFinite(blackKnee)) blackKnee = 0.05f;

            coldFogSoftness = IsFinite(coldFogSoftness) ? Mathf.Clamp(coldFogSoftness,0f,16f) : 8f;
            coldFogStrength = IsFinite(coldFogStrength) ? Mathf.Clamp01(coldFogStrength) : 0f;
            coldFogStart = IsFinite(coldFogStart) ? Mathf.Max(0f, coldFogStart) : 2f;
            coldFogEnd = IsFinite(coldFogEnd) ? Mathf.Max(coldFogStart + 0.01f, coldFogEnd) : coldFogStart + 12f;
            if (!IsFinite(coldFogColor.r) || !IsFinite(coldFogColor.g) || !IsFinite(coldFogColor.b))
                coldFogColor = new Color(0.28f, 0.31f, 0.38f, 1f);
            canvasHeight = Mathf.Clamp(canvasHeight, 360, 2160);
            styleStrength = IsFinite(styleStrength) ? Mathf.Clamp01(styleStrength) : 1f;
            columns = Mathf.Clamp(columns, 16, 1920);
            glyphAspectRatio = glyphAspectRatio <= 0f ? 0.58f : glyphAspectRatio;
            gamma = Mathf.Clamp(gamma, 0.05f, 4f);
            lumaExposure = Mathf.Clamp(lumaExposure, 0.1f, 8f);
            characterOffset = Mathf.Clamp(characterOffset, -9, 9);
            minimumGlyphIndex = Mathf.Clamp(minimumGlyphIndex, 0, GlyphCount - 1);
            localContrastStrength = Mathf.Clamp01(localContrastStrength);
            colorGain = Mathf.Max(0f, colorGain);
            colorLift = Mathf.Max(0f, colorLift);
            glyphAlpha = Mathf.Clamp01(glyphAlpha);
            backgroundOpacity = Mathf.Clamp01(backgroundOpacity);
            blackPoint = Mathf.Clamp01(blackPoint);
            blackKnee = Mathf.Clamp(blackKnee, 0.001f, 0.5f);
            glyphCount = Mathf.Clamp(glyphCount, 2, 64);
            rampCount = Mathf.Clamp(rampCount, 2, glyphCount);
            edgeSensitivity = Mathf.Clamp01(edgeSensitivity);
            depthFadeDistance = Mathf.Max(0f, depthFadeDistance);
            ditherStrength = Mathf.Clamp(ditherStrength, 0f, 0.5f);
            questionBase = Mathf.Clamp(questionBase, 0, 63);
            questionCount = Mathf.Clamp(questionCount, 0, 8);
            unknownCellSizeOS = Mathf.Max(0.01f, unknownCellSizeOS);
            unknownDensity = Mathf.Clamp(unknownDensity, 0.05f, 1f);
            glyphGutter = Mathf.Clamp(glyphGutter, 0f, 0.3f);
        }

        public static int CalculateRows(int columns, int width, int height, float glyphAspectRatio)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            return Mathf.Max(1, Mathf.RoundToInt(columns * (height / (float)width) * glyphAspectRatio));
        }

        public static int CalculateGlyphIndex(
            float luminance,
            float exposure,
            float gamma,
            int characterOffset,
            int minimumGlyphIndex)
        {
            if (!IsFinite(luminance)) luminance = 0f;
            if (!IsFinite(exposure)) exposure = 1.2f;
            if (!IsFinite(gamma)) gamma = 0.65f;

            exposure = Mathf.Clamp(exposure, 0.1f, 8f);
            gamma = Mathf.Clamp(gamma, 0.05f, 4f);
            var tone = Mathf.Pow(
                Mathf.Max(Mathf.Clamp01(luminance) * exposure, 0.00001f),
                gamma);
            var raw = Mathf.FloorToInt(tone * GlyphCount + characterOffset);
            return Mathf.Clamp(
                Mathf.Max(raw, minimumGlyphIndex),
                0,
                GlyphCount - 1);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
