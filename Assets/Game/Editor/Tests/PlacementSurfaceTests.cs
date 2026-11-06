using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.Tests
{
    public sealed class PlacementSurfaceTests
    {
        [Test]
        public void SmoothRotationCrossesWrapAndIsFrameRateIndependent()
        {
            Vector3 slow = new Vector3(0f, 350f, 0f), fast = slow, target = new Vector3(0f, 10f, 0f);
            for (int i = 0; i < 15; i++) slow = HeavyPlacement.ApproachAngles(slow, target, 1f / 30f, .07f);
            for (int i = 0; i < 60; i++) fast = HeavyPlacement.ApproachAngles(fast, target, 1f / 120f, .07f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(slow.y, fast.y)), Is.LessThan(.001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(slow.y, 10f)), Is.LessThan(.03f));
        }

        [Test]
        public void SupportNeedsAreaAroundGravityProjectionRatherThanAllFourCorners()
        {
            var triangle = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(0f, 1f) };
            Assert.That(HeavyPlacement.IsSupported(Vector2.zero, triangle, 3), Is.True);
            Assert.That(HeavyPlacement.IsSupported(new Vector2(.9f, .8f), triangle, 3), Is.False);
            Assert.That(HeavyPlacement.IsSupported(Vector2.zero,
                new[] { Vector2.left, Vector2.zero, Vector2.right }, 3), Is.False);
            Assert.That(HeavyPlacement.IsSupported(Vector2.zero, triangle, 2), Is.False);
        }

        [Test]
        public void RotationAlignsToSlopeAndSnapDoesNotDestroyContinuousAngles()
        {
            Vector3 normal = Quaternion.AngleAxis(20f, Vector3.right) * Vector3.up;
            Quaternion pose = HeavyPlacement.SurfaceRotation(normal, Vector3.forward, new Vector3(0f, 37f, 0f));
            Assert.That(Vector3.Dot(pose * Vector3.up, normal), Is.GreaterThan(.9999f));
            var raw = new Vector3(7f, 38f, -23f);
            Assert.That(HeavyPlacement.ResolveAngles(raw, false), Is.EqualTo(raw));
            Assert.That(HeavyPlacement.ResolveAngles(raw, true), Is.EqualTo(new Vector3(0f, 45f, -30f)));
            Assert.That(Quaternion.Angle(pose, HeavyPlacement.SurfaceRotation(normal, Vector3.forward,
                new Vector3(12f, 37f, 8f))), Is.GreaterThan(10f));
        }

        [Test]
        public void GravityAndFrictionRejectWallsCeilingsAndSlipperySlopes()
        {
            Assert.That(HeavyPlacement.SurfaceCanHold(Vector3.up, 0f), Is.True);
            Assert.That(HeavyPlacement.SurfaceCanHold(Vector3.right, 2f), Is.False);
            Assert.That(HeavyPlacement.SurfaceCanHold(Vector3.down, 2f), Is.False);
            Vector3 slope = Quaternion.AngleAxis(20f, Vector3.right) * Vector3.up;
            Assert.That(HeavyPlacement.SurfaceCanHold(slope, .6f), Is.True);
            Assert.That(HeavyPlacement.SurfaceCanHold(slope, 0f), Is.False);
            Assert.That(HeavyPlacement.SurfaceCanHold(
                Quaternion.AngleAxis(45f, Vector3.right) * Vector3.up, .6f), Is.False);
        }
    }
}