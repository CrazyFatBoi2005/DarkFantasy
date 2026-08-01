using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Guards the grip snap. The failure this exists for is silent: an item whose grip lands in
    /// the wrong place still renders, still moves with the hand, and reads as a badly placed
    /// socket rather than as arithmetic. The socket also carries an FBX unit counter-scale, so
    /// "it looked right on the cube" has already proven to mean nothing.
    /// </summary>
    public class HeldItemMathTests
    {
        private const float Tolerance = 1e-4f;

        /// <summary>
        /// The contract, stated as the thing that must be true afterwards: compose the pose this
        /// returns with the grip's own local pose and the grip has to land on the socket origin
        /// with the socket's axes. Checked through <see cref="Matrix4x4.TRS"/> — the same
        /// composition Unity performs on the transform, scale included.
        /// </summary>
        [Test]
        public void GripLandsOnSocketOrigin()
        {
            var gripPosition = new Vector3(0f, 0.09f, 0.02f);
            Quaternion gripRotation = Quaternion.Euler(12f, -40f, 7f);
            var scale = Vector3.one * 0.4f;

            HeldItemMath.LocalPoseUnderSocket(
                gripPosition, gripRotation, scale, out Vector3 itemPosition, out Quaternion itemRotation);

            Matrix4x4 item = Matrix4x4.TRS(itemPosition, itemRotation, scale);

            Assert.That(
                Vector3.Distance(item.MultiplyPoint3x4(gripPosition), Vector3.zero),
                Is.LessThan(Tolerance),
                "The grip point must sit exactly in the palm, not near it.");

            Assert.That(
                Quaternion.Angle(itemRotation * gripRotation, Quaternion.identity),
                Is.LessThan(0.01f),
                "The grip's axes must line up with the socket's, or the item lies in the hand crooked.");
        }

        /// <summary>
        /// The counter-scaled socket turned a 3.5 cm torch into a 3.5 x 9 m pillar once. The pose
        /// must come out of the item's OWN scale and nothing else, so a small prop and a large one
        /// with the same grip offset get poses that differ by exactly that scale.
        /// </summary>
        [Test]
        public void ScaleOnlyMovesTheOffset()
        {
            var gripPosition = new Vector3(0.1f, 0.2f, -0.3f);
            Quaternion gripRotation = Quaternion.Euler(0f, 90f, 0f);

            HeldItemMath.LocalPoseUnderSocket(
                gripPosition, gripRotation, Vector3.one, out Vector3 small, out Quaternion smallRotation);
            HeldItemMath.LocalPoseUnderSocket(
                gripPosition, gripRotation, Vector3.one * 3f, out Vector3 large, out Quaternion largeRotation);

            Assert.That(Vector3.Distance(large, small * 3f), Is.LessThan(Tolerance));
            Assert.That(Quaternion.Angle(smallRotation, largeRotation), Is.LessThan(0.01f),
                "Scale must not rotate the item.");
        }

        /// <summary>An item gripped at its own origin hangs straight off the socket.</summary>
        [Test]
        public void GripAtOrigin_IsIdentity()
        {
            HeldItemMath.LocalPoseUnderSocket(
                Vector3.zero, Quaternion.identity, Vector3.one,
                out Vector3 position, out Quaternion rotation);

            Assert.That(position, Is.EqualTo(Vector3.zero));
            Assert.That(Quaternion.Angle(rotation, Quaternion.identity), Is.LessThan(0.01f));
        }

        /// <summary>Tap places, hold throws, and the threshold itself counts as a throw.</summary>
        [Test]
        public void HoldLengthPicksTheVerb()
        {
            Assert.That(HeldItemMath.VerbForHold(0.05f, 0.35f), Is.EqualTo(HeldItemMath.Verb.Place));
            Assert.That(HeldItemMath.VerbForHold(0.35f, 0.35f), Is.EqualTo(HeldItemMath.Verb.Throw));
            Assert.That(HeldItemMath.VerbForHold(2f, 0.35f), Is.EqualTo(HeldItemMath.Verb.Throw));
        }
    }
}
