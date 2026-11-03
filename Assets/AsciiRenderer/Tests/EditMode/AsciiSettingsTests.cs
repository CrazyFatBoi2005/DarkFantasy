using System;
using NUnit.Framework;
using UnityEngine;

namespace AsciiRenderer.Tests
{
    public sealed class AsciiSettingsTests
    {
        [Test]
        public void ColdFog_RecoversFromNonFiniteAndReversedDistances()
        {
            var settings=new AsciiSettings {coldFogSoftness=float.NaN,coldFogStrength=float.NaN,coldFogStart=float.PositiveInfinity,coldFogEnd=-8};
            settings.Validate();
            Assert.That(settings.coldFogSoftness,Is.EqualTo(8f));
            Assert.That(settings.coldFogStrength,Is.EqualTo(0));
            Assert.That(settings.coldFogStart,Is.EqualTo(2));
            Assert.That(settings.coldFogEnd,Is.GreaterThan(settings.coldFogStart));
            settings.coldFogStrength=7;settings.coldFogEnd=float.NaN;settings.Validate();
            Assert.That(settings.coldFogStrength,Is.EqualTo(1));
            Assert.That(float.IsNaN(settings.coldFogEnd),Is.False);
        }

        [Test]
        public void Defaults_AreVisibleB1()
        {
            var value = new AsciiSettings();

            Assert.That(value.columns, Is.EqualTo(64));
            Assert.That(value.minimumGlyphIndex, Is.EqualTo(1));
            Assert.That(value.localContrastStrength, Is.InRange(0f, 1f));
        }

        [Test]
        public void Validate_ClampsUnsafeValues()
        {
            var value = new AsciiSettings
            {
                columns = 1,
                glyphAspectRatio = 0f,
                gamma = -2f,
                lumaExposure = 99f,
                characterOffset = 999,
                minimumGlyphIndex = -4,
                localContrastStrength = 3f,
                colorGain = -1f,
                colorLift = -1f
            };

            value.Validate();

            Assert.That(value.columns, Is.EqualTo(16));
            Assert.That(value.glyphAspectRatio, Is.EqualTo(0.58f).Within(0.001f));
            Assert.That(value.gamma, Is.EqualTo(0.05f));
            Assert.That(value.lumaExposure, Is.EqualTo(8f));
            Assert.That(value.characterOffset, Is.EqualTo(9));
            Assert.That(value.minimumGlyphIndex, Is.EqualTo(0));
            Assert.That(value.localContrastStrength, Is.EqualTo(1f));
            Assert.That(value.colorGain, Is.EqualTo(0f));
            Assert.That(value.colorLift, Is.EqualTo(0f));
        }

        [TestCase(96, 736, 1308, 0.58f, 99)]
        [TestCase(96, 3840, 2160, 0.58f, 31)]
        public void CalculateRows_UsesSourceAndGlyphAspect(
            int columns, int width, int height, float glyphAspect, int expected)
        {
            Assert.That(AsciiSettings.CalculateRows(columns, width, height, glyphAspect), Is.EqualTo(expected));
        }

        [TestCase(0, 100, "width")]
        [TestCase(100, 0, "height")]
        public void CalculateRows_InvalidDimension_ReportsCorrectParameter(
            int width, int height, string expectedParamName)
        {
            var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
                AsciiSettings.CalculateRows(96, width, height, 0.58f));

            Assert.That(exception.ParamName, Is.EqualTo(expectedParamName));
        }

        [Test]
        public void Validate_ReplacesNonFiniteValuesWithSafeDefaults()
        {
            var value = new AsciiSettings
            {
                glyphAspectRatio = float.NaN,
                gamma = float.PositiveInfinity,
                lumaExposure = float.NaN,
                localContrastStrength = float.NegativeInfinity,
                colorGain = float.NegativeInfinity,
                colorLift = float.NaN
            };

            value.Validate();

            Assert.That(value.glyphAspectRatio, Is.EqualTo(0.58f));
            Assert.That(value.gamma, Is.EqualTo(0.65f));
            Assert.That(value.lumaExposure, Is.EqualTo(1.2f));
            Assert.That(value.localContrastStrength, Is.EqualTo(0.2f));
            Assert.That(value.colorGain, Is.EqualTo(2f));
            Assert.That(value.colorLift, Is.EqualTo(0.12f));
        }

        [TestCase(-1, -1f, -10, 16, 0.05f, -9)]
        [TestCase(9999, 9f, 10, 1920, 4f, 9)]
        public void Validate_ClampsFiniteValuesToDocumentedBounds(
            int columns, float gamma, int characterOffset,
            int expectedColumns, float expectedGamma, int expectedCharacterOffset)
        {
            var value = new AsciiSettings
            {
                columns = columns,
                gamma = gamma,
                characterOffset = characterOffset
            };

            value.Validate();

            Assert.That(value.columns, Is.EqualTo(expectedColumns));
            Assert.That(value.gamma, Is.EqualTo(expectedGamma));
            Assert.That(value.characterOffset, Is.EqualTo(expectedCharacterOffset));
        }

        [TestCase(0f, 1)]
        [TestCase(1f, 9)]
        public void CalculateGlyphIndex_RespectsMinimumAndMaximum(float luminance, int expected)
        {
            Assert.That(
                AsciiSettings.CalculateGlyphIndex(luminance, 1f, 1f, 0, 1),
                Is.EqualTo(expected));
        }

        [Test]
        public void CalculateGlyphIndex_AppliesOffsetBeforeMinimumDensity()
        {
            Assert.That(AsciiSettings.CalculateGlyphIndex(0.25f, 1f, 1f, -9, 2), Is.EqualTo(2));
        }
    }
}
