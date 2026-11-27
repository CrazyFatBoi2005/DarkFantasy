using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class NightCaptureLadderTests
    {
        [TestCase(0f, -2.15f, 0f, false)]
        [TestCase(0f, -1.25f, .05f, true)]
        [TestCase(.5f, -.35f, .5f, false)]
        [TestCase(0f, .11f, 0f, false)]
        [TestCase(.1f, -1.35f, 0f, true)]
        public void CaptureReachExcludesGroundAndOffsetsOutsideTheSill(
            float side, float vertical, float along, bool expected)
        {
            var sill = new Vector3(4f, 8f, -5f);
            var feet = sill + new Vector3(side, vertical, along);
            Assert.That(HouseWindowLadder.IsWithinCaptureReach(feet, sill, 1.3f, .6f, .1f), Is.EqualTo(expected));
        }
    }
}
