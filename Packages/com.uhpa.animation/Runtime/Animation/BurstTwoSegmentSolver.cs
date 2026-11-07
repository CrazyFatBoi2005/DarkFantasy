using Unity.Mathematics;

namespace UHPA.Animation
{
    public struct BurstLimbGeometry
    {
        public float3 Root;
        public float UpperLength, LowerLength;
        public quaternion UpperRotation, LowerRotation;
        public float3 UpperAxis, LowerAxis;
        public float2 FlexionLimitsRadians;
        // Knee/elbow front direction in the upper bone's local frame (zero = unknown). Used to fix the
        // twist about the upper bone so the hinge faces the bend instead of a minimal-arc roll.
        public float3 BendAxisLocal;
    }

    public struct BurstLimbTarget
    {
        public float3 Position, BendDirection;
        public quaternion Rotation;
    }

    public struct BurstLimbSolution
    {
        public float3 Root, Joint, End;
        public quaternion UpperRotation, LowerRotation, EndRotation;
        public float Error;
        public bool Unreachable, Valid;
    }

    // Not [BurstCompile]: Burst-compiled static entry points cannot return structs (BC1064).
    // The solver is plain Burst-compatible code that compiles inside the calling job.
    public static class BurstTwoSegmentSolver
    {
        public static BurstLimbSolution Solve(in BurstLimbGeometry limb, in BurstLimbTarget target)
        {
            float a = limb.UpperLength;
            float b = limb.LowerLength;
            if (!math.isfinite(a) || !math.isfinite(b) || a <= 0 || b <= 0
                || !Finite(limb.Root) || !Finite(target.Position) || !Finite(target.BendDirection)
                || !Finite(limb.UpperAxis) || !Finite(limb.LowerAxis)
                || !Finite(limb.UpperRotation) || !Finite(limb.LowerRotation)
                || !Finite(target.Rotation) || !math.all(math.isfinite(limb.FlexionLimitsRadians)))
                return default;

            // Share the managed oracle's pure vector primitives at this cancellation-sensitive boundary.
            // A nearly parallel hint can amplify an ulp in the forward direction into millimetres at the joint.
            UnityEngine.Vector3 delta = (UnityEngine.Vector3)target.Position - (UnityEngine.Vector3)limb.Root;
            float requested = delta.magnitude;
            var direction = requested > 1e-8f ? delta / requested : UnityEngine.Vector3.up;
            float3 forward = direction;
            float minAngle = math.clamp(limb.FlexionLimitsRadians.x, 0, math.PI);
            float maxAngle = math.clamp(limb.FlexionLimitsRadians.y, minAngle, math.PI);
            float minimum = math.sqrt(math.max(0, a * a + b * b + 2 * a * b * math.cos(maxAngle)));
            float maximum = math.sqrt(math.max(0, a * a + b * b + 2 * a * b * math.cos(minAngle)));
            // Unity's Clamp tests the lower bound first, including the fully folded zero-distance case.
            float lowerBound = math.max(minimum, 1e-7f * math.max(a, b));
            float distance = requested < lowerBound ? lowerBound : requested > maximum ? maximum : requested;
            float3 bend = ResolveBend(target.BendDirection, direction);
            float projection = (distance * distance + a * a - b * b) / (2 * distance);
            float altitude = math.sqrt(math.max(0, a * a - projection * projection));
            float3 joint = AddUnity(AddUnity(limb.Root, ScaleUnity(forward, projection)), ScaleUnity(bend, altitude));
            float3 end = AddUnity(limb.Root, ScaleUnity(forward, distance));
            quaternion upper = math.mul(FromToRotation(math.rotate(limb.UpperRotation, limb.UpperAxis), joint - limb.Root), limb.UpperRotation);
            quaternion lower = math.mul(FromToRotation(math.rotate(limb.LowerRotation, limb.LowerAxis), end - joint), limb.LowerRotation);
            float error = MagnitudeUnity(SubtractUnity(end, target.Position));
            return new BurstLimbSolution
            {
                Root = limb.Root, Joint = joint, End = end,
                UpperRotation = upper, LowerRotation = lower, EndRotation = target.Rotation,
                Error = error, Unreachable = error > 1e-5f * math.max(a, b),
                Valid = Finite(joint) && Finite(end) && Finite(upper) && Finite(lower) && math.isfinite(error)
            };
        }

        /// <summary>Contact IK for a knee: retain segment lengths and clamp anatomical flexion.
        /// An unreachable knee is projected onto the thigh sphere and reported, never stretched.</summary>
        public static BurstLimbSolution SolveMiddle(in BurstLimbGeometry limb, in BurstLimbTarget target,
            float3 trailingDirection)
        {
            if (!Finite(trailingDirection)) return default;
            // Reuse the ordinary solver's validation before constructing a contact solution.
            var validation = Solve(limb, target);
            if (!validation.Valid) return default;
            float3 thigh = math.normalizesafe(target.Position - limb.Root, new float3(0, -1, 0));
            float3 knee = limb.Root + thigh * limb.UpperLength;
            float3 trailing = math.normalizesafe(trailingDirection, new float3(0, 0, -1));
            float flexion = math.acos(math.clamp(math.dot(thigh, trailing), -1f, 1f));
            float minimum = math.clamp(limb.FlexionLimitsRadians.x, 0, math.PI);
            float maximum = math.clamp(limb.FlexionLimitsRadians.y, minimum, math.PI);
            float angle = math.clamp(flexion, minimum, maximum);
            float3 lateral = math.normalizesafe(trailing - thigh * math.dot(trailing, thigh),
                math.normalizesafe(math.cross(thigh, new float3(1, 0, 0)), new float3(0, 0, -1)));
            float3 shin = thigh * math.cos(angle) + lateral * math.sin(angle);
            float3 end = knee + shin * limb.LowerLength;
            float error = math.distance(knee, target.Position);
            quaternion upper = math.mul(FromToRotation(math.rotate(limb.UpperRotation, limb.UpperAxis), thigh), limb.UpperRotation);
            // Twist about the thigh so the knee front faces away from the folded shin (hinge plane),
            // rather than whatever roll the minimal swing from the incoming pose leaves (which
            // wrings the skin like a candy wrapper on large swings).
            if (math.lengthsq(limb.BendAxisLocal) > 1e-8f)
            {
                float3 front = math.rotate(upper, limb.BendAxisLocal);
                front -= thigh * math.dot(front, thigh);
                float3 desired = -(shin - thigh * math.dot(shin, thigh));
                if (math.lengthsq(front) > 1e-8f && math.lengthsq(desired) > 1e-8f)
                {
                    front = math.normalize(front); desired = math.normalize(desired);
                    float twist = math.atan2(math.dot(math.cross(front, desired), thigh), math.dot(front, desired));
                    upper = math.mul(quaternion.AxisAngle(thigh, twist), upper);
                }
            }
            // The lower bone follows the twisted upper bone (incoming relative rotation), so the
            // knee does not counter-roll against the thigh.
            quaternion lowerBase = math.mul(upper, math.mul(math.inverse(limb.UpperRotation), limb.LowerRotation));
            quaternion lower = math.mul(FromToRotation(math.rotate(lowerBase, limb.LowerAxis), shin), lowerBase);
            return new BurstLimbSolution
            {
                Root = limb.Root, Joint = knee, End = end,
                UpperRotation = upper, LowerRotation = lower, EndRotation = target.Rotation,
                Error = error, Unreachable = error > 1e-5f * limb.UpperLength,
                Valid = Finite(knee) && Finite(end) && Finite(upper) && Finite(lower) && math.isfinite(error)
            };
        }

        /// <summary>Upper-to-end distance at the joint's extension limit (minimum flexion).</summary>
        public static float MaximumReach(in BurstLimbGeometry limb)
        {
            float interior = math.PI - math.clamp(limb.FlexionLimitsRadians.x, 0f, math.PI);
            return math.sqrt(math.max(0f, limb.UpperLength * limb.UpperLength + limb.LowerLength * limb.LowerLength
                - 2f * limb.UpperLength * limb.LowerLength * math.cos(interior)));
        }

        /// <summary>
        /// Kneeling leg with a rolling shin contact: the floor touches the front of the upper shin,
        /// so the knee joint may sit up to <paramref name="rollMax"/> ahead of the contact along the
        /// floor while the contact stays put. The joint is placed on that segment at thigh length
        /// from the hip (the branch behind the hip), clamped to the segment; this is continuous in
        /// all inputs, unlike projecting a fixed knee point onto the thigh-sphere/floor circle.
        /// </summary>
        public static BurstLimbSolution SolveRollingKnee(in BurstLimbGeometry limb, in BurstLimbTarget contact,
            float3 trailingDirection, float3 normal, float depth, float rollMax)
        {
            if (!Finite(trailingDirection) || !Finite(normal) || !math.isfinite(depth) || !math.isfinite(rollMax))
                return default;
            float3 up = math.normalizesafe(normal, new float3(0, 1, 0));
            float3 shin = math.normalizesafe(trailingDirection, new float3(0, 0, -1));
            float3 forward = -(shin - up * math.dot(shin, up));
            forward = math.normalizesafe(forward, math.normalizesafe(math.cross(new float3(1, 0, 0), up), new float3(0, 0, 1)));
            float3 origin = contact.Position + up * depth;
            float3 relative = limb.Root - origin;
            float along = math.dot(relative, forward);
            float radial = limb.UpperLength * limb.UpperLength - math.lengthsq(relative - forward * along);
            // Of the two thigh-sphere intersections pick the one nearest the roll segment [0, rollMax]
            // (the joint over the planted contact), then clamp into the segment.
            float limit = math.max(0f, rollMax);
            float roll;
            if (radial >= 0f)
            {
                float w = math.sqrt(radial);
                float behind = along - w, ahead = along + w;
                float db = math.max(0f, math.max(-behind, behind - limit));
                float da = math.max(0f, math.max(-ahead, ahead - limit));
                float nearest = db <= da ? behind : ahead;
                roll = math.clamp(nearest, 0f, limit);
                // Clamping inside the thigh sphere would make the rigid thigh overshoot through the
                // floor; there keep the exact intersection (joint slightly off the roll segment).
                // Only small excursions (a planted knee's residual); a swinging knee passing under the
                // hip would otherwise flip between the two far intersections.
                if (roll != nearest && math.abs(nearest - roll) <= .5f * limit
                    && math.lengthsq(origin + forward * roll - limb.Root) < limb.UpperLength * limb.UpperLength)
                    roll = nearest;
            }
            else roll = math.clamp(along, 0f, limit);
            var jointTarget = contact;
            jointTarget.Position = origin + forward * roll;
            var solved = SolveMiddle(limb, jointTarget, trailingDirection);
            if (solved.Valid)
            {
                solved.Error = math.distance(solved.Joint, jointTarget.Position);
                solved.Unreachable = solved.Error > 1e-3f * limb.UpperLength;
            }
            return solved;
        }

        public static BurstLimbSolution SolveMiddleContact(in BurstLimbGeometry limb, in BurstLimbTarget contact,
            float3 trailingDirection, float3 normal, float depth)
        {
            var jointTarget = contact;
            jointTarget.Position -= UHPA.Gait.CrawlContact.KneeOffset(trailingDirection, normal, depth);
            var solved = SolveMiddle(limb, jointTarget, trailingDirection);
            for (int iteration = 0; iteration < 1 && solved.Valid; iteration++)
            {
                float3 offset = UHPA.Gait.CrawlContact.KneeOffset(solved.End-solved.Joint, normal, depth);
                float height = math.dot(solved.Joint+offset-contact.Position,normal);
                if (height >= -1e-7f) break;
                // Intersect the thigh sphere with the material-contact plane. Repeatedly raising
                // a target along an almost vertical thigh otherwise projects back below the floor.
                float h = math.clamp(math.dot(contact.Position-offset-limb.Root,normal)+1e-6f,
                    -limb.UpperLength, limb.UpperLength);
                float3 tangent = jointTarget.Position-limb.Root;
                tangent -= normal*math.dot(tangent,normal);
                float3 fallback = math.cross(normal,new float3(1,0,0));
                tangent = math.normalizesafe(tangent,math.normalizesafe(fallback,new float3(0,0,1)));
                jointTarget.Position = limb.Root+normal*h
                    + tangent*math.sqrt(math.max(0f,limb.UpperLength*limb.UpperLength-h*h));
                solved = SolveMiddle(limb,jointTarget,trailingDirection);
            }
            if (solved.Valid)
            {
                float3 material = solved.Joint+UHPA.Gait.CrawlContact.KneeOffset(solved.End-solved.Joint,normal,depth);
                solved.Error = math.distance(material,contact.Position);
                solved.Unreachable = solved.Error > 1e-5f*limb.UpperLength;
            }
            return solved;
        }

        public static quaternion FromToRotation(float3 from, float3 to)
        {
            float fromLength = MagnitudeUnity(from);
            float toLength = MagnitudeUnity(to);
            if (!math.isfinite(fromLength) || !math.isfinite(toLength) || fromLength < 1e-15f || toLength < 1e-15f)
                return quaternion.identity;
            from = DivideUnity(from, fromLength);
            to = DivideUnity(to, toLength);
            float dot = math.clamp(math.dot(from, to), -1, 1);
            float3 cross = math.cross(from, to);
            if (math.lengthsq(cross) < 1e-12f)
            {
                if (dot >= 0)
                    return quaternion.identity;
                // A half turn has no unique axis. Pick a stable orthogonal one, as Unity does.
                float3 axis = math.abs(from.z) > .70710678f
                    ? new float3(0, -from.z, from.y)
                    : new float3(-from.y, from.x, 0);
                return new quaternion(new float4(math.normalize(axis), 0));
            }
            // atan2 keeps near-antiparallel vectors well conditioned (1 + dot loses precision).
            return quaternion.AxisAngle(math.normalize(cross), math.atan2(math.length(cross), dot));
        }

        private static float3 ResolveBend(float3 hint, UnityEngine.Vector3 direction)
        {
            var hintVector = (UnityEngine.Vector3)hint;
            var projected = UnityEngine.Vector3.ProjectOnPlane(hintVector, direction);
            // A hint within ~0.06 degrees of the reach direction leaves a residue dominated by rounding error;
            // normalizing it yields a bend that is not perpendicular to the limb and stretches the segments.
            // Treat it like the managed solver's zero-hint case (bend plane undefined) and use the fallback axis.
            // Deliberate deviation from TwoSegmentSolver, which keeps the ill-conditioned residue.
            if (projected.sqrMagnitude < 1e-10f || projected.sqrMagnitude < 1e-6f * hintVector.sqrMagnitude)
                projected = UnityEngine.Vector3.ProjectOnPlane(
                    UnityEngine.Mathf.Abs(direction.y) < .9f ? UnityEngine.Vector3.up : UnityEngine.Vector3.forward,
                    direction);
            projected.Normalize();
            // Re-orthogonalize once so rounding can never tilt the bend out of the plane normal to the reach.
            projected -= direction * UnityEngine.Vector3.Dot(projected, direction);
            projected.Normalize();
            return projected;
        }

        private static float DotUnity(float3 left, float3 right) =>
            (left.x * right.x + left.y * right.y) + left.z * right.z;
        private static float MagnitudeUnity(float3 value) => (float)math.sqrt((double)DotUnity(value, value));
        private static float3 DivideUnity(float3 value, float divisor) =>
            new float3(value.x / divisor, value.y / divisor, value.z / divisor);
        private static float3 ScaleUnity(float3 value, float scale) =>
            new float3(value.x * scale, value.y * scale, value.z * scale);
        private static float3 AddUnity(float3 left, float3 right) =>
            new float3(left.x + right.x, left.y + right.y, left.z + right.z);
        private static float3 SubtractUnity(float3 left, float3 right) =>
            new float3(left.x - right.x, left.y - right.y, left.z - right.z);

        public static bool Finite(float3 value) => math.all(math.isfinite(value));
        public static bool Finite(quaternion value) => math.all(math.isfinite(value.value)) && math.lengthsq(value.value) > 1e-12f;
    }
}
