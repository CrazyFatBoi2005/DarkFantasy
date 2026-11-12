using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class PlayerPortraitTests
    {
        [Test]
        public void TransparentPixelsStayEmptyEvenIfRgbContainsColor()
        {
            Assert.That(PlayerPortrait.Glyph(new Color32(255, 255, 255, 0)), Is.EqualTo(' '));
        }
        [Test]
        public void ShadowedBodyRemainsDistinctFromEmptyBackground()
        {
            Assert.That(PlayerPortrait.Glyph(new Color32(0, 0, 0, 255)), Is.Not.EqualTo(' '));
            Assert.That(PlayerPortrait.Glyph(new Color32(255, 255, 255, 255)), Is.EqualTo('@'));
        }
        [Test]
        public void BrighterSurfaceUsesDenserGlyphs()
        {
            const string ramp = " .,:;irsXA253hMHGS#9B&@";
            int previous = 0;
            for (int value = 0; value <= 255; value++)
            {
                int next = ramp.IndexOf(PlayerPortrait.Glyph(new Color32((byte)value, (byte)value, (byte)value, 255)));
                Assert.That(next, Is.GreaterThanOrEqualTo(previous));
                previous = next;
            }
        }
    }
}
