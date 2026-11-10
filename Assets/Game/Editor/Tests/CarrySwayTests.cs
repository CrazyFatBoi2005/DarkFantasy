using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class CarrySwayTests
    {
        [Test]
        public void StationaryHandHasNoWalkSway()
        {
            Assert.That(ItemCarryPose.ResolveSwayAngles(.23f, 0, Vector2.zero, Vector3.one, 1.5f), Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void SuddenTurnsAndRunningStayBounded()
        {
            var angles = ItemCarryPose.ResolveSwayAngles(.23f, 100, new Vector2(10000, -10000), Vector3.one, 1.5f);
            Assert.That(Mathf.Abs(angles.x), Is.LessThanOrEqualTo(2.5f));
            Assert.That(Mathf.Abs(angles.y), Is.LessThanOrEqualTo(2.5f));
            Assert.That(Mathf.Abs(angles.z), Is.LessThanOrEqualTo(1f));
        }
        [Test]
        public void RotatingWristStillSolvesAroundSameDisplayPoint()
        {
            var target = new Vector3(.3f, 1.5f, .4f);
            var socketInHand = Quaternion.Euler(20, 30, -15);
            var displayInSocket = new Vector3(.04f, .2f, -.1f);
            var wristOffset = new Vector3(.01f, .02f, .03f);
            for (int i=0; i<24; i++)
            {
                var sway = Quaternion.Euler(ItemCarryPose.ResolveSwayAngles(i/24f, 1, new Vector2(0, 60), Vector3.one, 1.5f));
                var socket = Quaternion.Euler(10, 40, 0) * sway;
                var wrist = socket * Quaternion.Inverse(socketInHand);
                var position = ItemCarryPose.SolveDisplayWrist(target, socket, displayInSocket, wrist, wristOffset);
                Assert.That(Vector3.Distance(position + socket*displayInSocket + wrist*wristOffset, target), Is.LessThan(.000001f));
            }
        }
    }
}
