using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Small, smoothed shoulder correction after animation and springs; never stretches a bone.</summary>
    public sealed class ArmPoseClearance
    {
        private readonly Transform upper, elbow, hand;
        private readonly Quaternion? palmBasis;
        private Quaternion input, output, correction = Quaternion.identity;
        private bool written;
        public ArmPoseClearance(Transform upper, Transform elbow, Transform hand, Quaternion? palmBasis = null)
        {
            this.upper = upper; this.elbow = elbow; this.hand = hand;
            this.palmBasis = palmBasis;
        }

        public void RestoreOwnOutput()
        {
            if (written && upper != null && Mathf.Abs(Quaternion.Dot(upper.localRotation, output)) > .99999f)
                upper.localRotation = input;
            written = false;
        }

        public void Reset() { written = false; correction = Quaternion.identity; }

        internal void RestAt(Vector3 wrist, Vector3 pole, Vector3 fingers)
        {
            if (upper == null || elbow == null || hand == null) return;
            correction = Quaternion.identity;
            DarkFantasy.Items.ItemCarryPose.SolveArm(upper, elbow, hand, wrist, pole);
            if (palmBasis is Quaternion basis)
            {
                var rotation = Quaternion.LookRotation(fingers, Vector3.up) * Quaternion.Inverse(basis);
                DarkFantasy.Items.ItemCarryPose.ShareWristTwist(elbow, hand, rotation, .35f);
            }
        }

        public void Apply(Vector3 outward, Vector3 torsoUp, Vector3 torsoForward,
            Vector3 hips, Vector3 shoulderCentre, float halfWidth, float degrees, float dt, bool immediate, float weight = 1f, Transform carried = null, Vector3 carriedCentre = default, float carriedRadius = 0f, float carriedTorsoMargin = 1.5f)
        {
            if (upper == null || elbow == null || hand == null) return;
            input = upper.localRotation;
            Vector3 direction = (elbow.position - upper.position).normalized;
            float minimum = Mathf.Sin(Mathf.Clamp(degrees, 0f, 40f) * Mathf.Deg2Rad);
            Vector3 inPlane = Vector3.ProjectOnPlane(direction, outward);
            if (Vector3.Dot(direction, outward) < minimum && inPlane.sqrMagnitude > .00001f)
            {
                Vector3 widened = inPlane.normalized * Mathf.Sqrt(1f - minimum * minimum) + outward * minimum;
                upper.rotation = Quaternion.FromToRotation(direction, widened) * upper.rotation;
            }
            // A bent forearm may still carry the hand through the torso despite a wide elbow.
            float height = Vector3.Dot(hand.position - hips, torsoUp);
            float torsoHeight = Vector3.Dot(shoulderCentre - hips, torsoUp);
            Vector3 centre = hips + torsoUp * Mathf.Clamp(height, 0f, torsoHeight);
            Vector3 offset = hand.position - centre;
            float side = Vector3.Dot(offset, outward);
            float depth = Mathf.Abs(Vector3.Dot(offset, torsoForward));
            float clearance = halfWidth * 1.05f;
            if (height > -halfWidth && height < torsoHeight + halfWidth * .25f
                && depth < halfWidth * .9f && side < clearance)
            {
                Vector3 from = hand.position - upper.position;
                Vector3 to = from + outward * (clearance - side);
                if (from.sqrMagnitude > .000001f && to.sqrMagnitude > .000001f)
                {
                    Quaternion avoid = Quaternion.FromToRotation(from, to);
                    upper.rotation = Quaternion.RotateTowards(Quaternion.identity, avoid, 30f) * upper.rotation;
                }
            }
            AvoidCarriedSphere(carried, carriedCentre, carriedRadius, outward, torsoUp, torsoForward,
                hips, shoulderCentre, halfWidth, carriedTorsoMargin);
            Quaternion desired = Quaternion.Inverse(input) * upper.localRotation;
            upper.localRotation = input;
            float blend = immediate ? 1f : 1f - Mathf.Exp(-Mathf.Max(dt, 0f) / .06f);
            correction = Quaternion.Slerp(correction, desired, blend);
            output = input * Quaternion.Slerp(Quaternion.identity, correction, Mathf.Clamp01(weight));
            upper.localRotation = output;
            // Interpolation may lag the boundary, but a full-strength carry must stay outside
            // the torso this frame. Partial masks retain their declared blending semantics.
            if (weight >= .999f)
                AvoidCarriedSphere(carried, carriedCentre, carriedRadius, outward, torsoUp, torsoForward,
                    hips, shoulderCentre, halfWidth, carriedTorsoMargin);
            output = upper.localRotation;
            written = true;
        }
        private void AvoidCarriedSphere(Transform carried, Vector3 localCentre, float radius,
            Vector3 outward, Vector3 up, Vector3 forward, Vector3 hips, Vector3 shoulders, float halfWidth, float torsoMargin)
        {
            if (carried == null || radius <= 0f) return;
            for (int iteration = 0; iteration < 2; iteration++)
            {
                Vector3 point = carried.TransformPoint(localCentre);
                float height = Vector3.Dot(point - hips, up);
                float torsoHeight = Vector3.Dot(shoulders - hips, up);
                Vector3 axis = hips + up * Mathf.Clamp(height, 0f, torsoHeight);
                Vector3 offset = point - axis;
                float side = Vector3.Dot(offset, outward);
                float clearance = halfWidth * Mathf.Max(1f, torsoMargin) + radius;
                if (height < -halfWidth - radius || height > torsoHeight + halfWidth * .25f + radius
                    || Mathf.Abs(Vector3.Dot(offset, forward)) >= clearance || side >= clearance) return;
                Vector3 from = point - upper.position;
                Vector3 to = from + outward * (clearance - side);
                if (from.sqrMagnitude > .000001f && to.sqrMagnitude > .000001f)
                    upper.rotation = Quaternion.RotateTowards(Quaternion.identity,
                        Quaternion.FromToRotation(from, to), 30f) * upper.rotation;
            }
        }
    }
}
