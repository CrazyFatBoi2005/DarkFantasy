using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class ResponsiveMenuTests
    {
        [TestCase(1600f, 900f)]
        [TestCase(1100f, 900f)]
        [TestCase(900f, 1600f)]
        [TestCase(3440f, 1440f)]
        public void CompositionStaysInsideSafeAreaWithUniformScale(float width, float height)
        {
            var available = new Vector2(width, height);
            float scale = ResponsiveMenuLayout.FitScale(available);
            Assert.That(scale, Is.InRange(0f, 1f));
            Assert.That(ResponsiveMenuLayout.DesignSize.x * scale, Is.LessThanOrEqualTo(width - 40f + 0.01f));
            Assert.That(ResponsiveMenuLayout.DesignSize.y * scale, Is.LessThanOrEqualTo(height - 40f + 0.01f));
        }

        [Test]
        public void NotchAndSystemInsetsBecomeCorrectAnchors()
        {
            var result = ResponsiveMenuLayout.NormalizedSafeArea(new Rect(100, 50, 1800, 900), new Vector2(2000, 1000));
            Assert.That(result.xMin, Is.EqualTo(0.05f).Within(0.0001f));
            Assert.That(result.yMin, Is.EqualTo(0.05f).Within(0.0001f));
            Assert.That(result.xMax, Is.EqualTo(0.95f).Within(0.0001f));
            Assert.That(result.yMax, Is.EqualTo(0.95f).Within(0.0001f));
        }

        [Test]
        public void InvalidScreenDoesNotProduceInfiniteAnchors()
        {
            Assert.That(ResponsiveMenuLayout.NormalizedSafeArea(new Rect(), Vector2.zero), Is.EqualTo(new Rect(0, 0, 1, 1)));
            Assert.That(ResponsiveMenuLayout.FitScale(Vector2.zero), Is.Zero);
        }
    }
}
