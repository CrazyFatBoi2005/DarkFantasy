using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>
    /// The pure half of holding something: where an item has to sit under a hand socket so that
    /// its own grip point lands in the palm, and which verb a press length asks for.
    ///
    /// Static and Unity-object-free on purpose. Everything else in this folder is plumbing that
    /// only misbehaves visibly; this is the part that fails SILENTLY — a grip off by a rotation
    /// looks like "the artist placed the socket badly", and the socket carries an FBX unit
    /// counter-scale (see <c>PlayerZombieSetup.BuildItemSocket</c>) that already turned a 3.5 cm
    /// torch into a 3.5 x 9 m pillar once. Numbers that can lie like that get a test.
    /// </summary>
    public static class HeldItemMath
    {
        /// <summary>What a press of the take/drop key resolved to.</summary>
        public enum Verb
        {
            /// <summary>Short press: set the item down where the hand is.</summary>
            Place,

            /// <summary>Long press: launch it.</summary>
            Throw,
        }

        /// <summary>
        /// Local pose the item root must take, parented under the socket, for its grip child to
        /// coincide with the socket's own origin and axes.
        ///
        /// Derivation: the item's local matrix composed with the grip's local matrix has to come
        /// out identity, so the item's is the grip's inverse. Written out rather than left to
        /// <c>Matrix4x4.inverse</c> because the scale has to survive: the grip offset is measured
        /// in the item's UNSCALED local space, and the item root keeps whatever scale the prop was
        /// authored at, so the offset is scaled before it is rotated — exactly the order
        /// <c>Matrix4x4.TRS</c> would apply it in.
        ///
        /// ponytail: exact for uniform item scale. A NON-uniformly scaled root with a rotated grip
        /// shears, and the grip's axes then land a degree or two off while its position stays
        /// exact. Authoring fix if it ever shows: scale the mesh child, leave the root at one.
        /// </summary>
        /// <param name="gripLocalPosition">Grip position in the item root's local space.</param>
        /// <param name="gripLocalRotation">Grip rotation in the item root's local space.</param>
        /// <param name="itemLocalScale">The item root's own scale, kept as authored.</param>
        public static void LocalPoseUnderSocket(
            Vector3 gripLocalPosition,
            Quaternion gripLocalRotation,
            Vector3 itemLocalScale,
            out Vector3 itemLocalPosition,
            out Quaternion itemLocalRotation)
        {
            itemLocalRotation = Quaternion.Inverse(gripLocalRotation);
            itemLocalPosition = -(itemLocalRotation * Vector3.Scale(itemLocalScale, gripLocalPosition));
        }

        /// <summary>
        /// One key, two verbs, split by how long it was down. Design B4: tap puts the thing down,
        /// hold throws it. The threshold is a feel number and belongs in the inspector, not here.
        /// </summary>
        public static Verb VerbForHold(float heldSeconds, float throwThresholdSeconds)
        {
            return heldSeconds >= throwThresholdSeconds ? Verb.Throw : Verb.Place;
        }
    }
}
