using NUnit.Framework;
using UnityEngine;
using UHPA.Solvers;
namespace UHPA.Tests
{
    public sealed class TwoSegmentSolverTests
    {
        private static LimbGeometry Geometry(Quaternion rotation = default) => new LimbGeometry(Vector3.zero, 1, 1, new JointFrame(rotation == default ? Quaternion.identity : rotation, rotation == default ? Quaternion.identity : rotation, Vector3.up, Vector3.up), new Vector2(0, 180));
        [Test]
        public void ReachableTargetPreservesSegmentLengths()
        {
            var s = TwoSegmentSolver.Solve(Geometry(), new LimbTarget(Vector3.up, Vector3.forward, Quaternion.identity));
            Assert.That(Vector3.Distance(s.Root, s.Joint), Is.EqualTo(1).Within(1e-4));
            Assert.That(Vector3.Distance(s.Joint, s.End), Is.EqualTo(1).Within(1e-4));
            Assert.That(s.Error, Is.LessThan(1e-4));
        }
        [Test]
        public void UnreachableTargetIsClamped()
        {
            var s = TwoSegmentSolver.Solve(Geometry(), new LimbTarget(Vector3.up * 4, Vector3.forward, Quaternion.identity));
            Assert.That(s.Unreachable, Is.True);
            Assert.That(s.End.magnitude, Is.EqualTo(2).Within(1e-4));
            Assert.That(s.Error, Is.EqualTo(2).Within(1e-4));
        }
        [Test]
        public void ZeroLengthIsRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => TwoSegmentSolver.Solve(new LimbGeometry(Vector3.zero, 0, 1, default, new Vector2(0, 180)), new LimbTarget(Vector3.up, Vector3.forward, Quaternion.identity)));
        }
        [Test]
        public void FullyFoldedCoincidentTargetHasFinitePreservedSegments()
        {
            var g = new LimbGeometry(Vector3.zero, 1, 1, new JointFrame(Quaternion.identity, Quaternion.identity, Vector3.up, Vector3.up), new Vector2(180, 180));
            var s = TwoSegmentSolver.Solve(g, new LimbTarget(Vector3.zero, Vector3.forward, Quaternion.identity));
            Assert.That(float.IsNaN(s.Joint.x) || float.IsNaN(s.Joint.y) || float.IsNaN(s.Joint.z), Is.False);
            Assert.That(Vector3.Distance(s.Root, s.Joint), Is.EqualTo(1).Within(1e-4));
            Assert.That(Vector3.Distance(s.Joint, s.End), Is.EqualTo(1).Within(1e-4));
        }
        [Test]
        public void MirroredSideKeepsConfiguredBend()
        {
            var a = TwoSegmentSolver.Solve(Geometry(), new LimbTarget(Vector3.up, Vector3.right, Quaternion.identity));
            var b = TwoSegmentSolver.Solve(Geometry(), new LimbTarget(Vector3.up, Vector3.left, Quaternion.identity));
            Assert.That(a.Joint.x, Is.GreaterThan(0));
            Assert.That(b.Joint.x, Is.LessThan(0));
        }
        [Test]
        public void RotatedLocalAxesPreserveWorldTarget()
        {
            var rotation = Quaternion.Euler(23, 51, 87);
            var s = TwoSegmentSolver.Solve(Geometry(rotation), new LimbTarget(new Vector3(.5f, 1, .3f), Vector3.forward, Quaternion.identity));
            Assert.That(s.Error, Is.LessThan(1e-4));
            Assert.That(Vector3.Angle(s.UpperRotation * Vector3.up, s.Joint - s.Root), Is.LessThan(.02f));
        }
    }
}
