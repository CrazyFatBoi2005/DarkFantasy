using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public enum UHPATerrainBlockedReason : byte { None, ObstacleTooHigh, InsufficientLandingSpace }
    public enum UHPATerrainAction : byte { None, StepOver, Mantle, Vault }

    /// <summary>Per-body terrain advice. The controller continues to own root motion and action selection.</summary>
    public struct UHPATerrainFeedback
    {
        public byte Blocked;
        public UHPATerrainBlockedReason Reason;
        public float3 Point, Normal;
        public UHPATerrainAction SuggestedAction;
    }

    /// <summary>An isolated raised surface with confirmed floor beyond it. Near/Far are conservative
    /// horizontal bounds on the supporting plane; Height is vertical elevation above that plane.</summary>
    public struct UHPAObstacleSpan
    {
        public byte Valid;
        public float3 Near, Far;
        public float Height;
        /// <summary>Horizontal uncertainty of each sampled edge (metres); zero for exact/manual spans.</summary>
        public float EdgeResolution;
        public float3 Normal;
    }

    /// <summary>Pure reduction of bounded lookahead samples; valid in Burst and independent of physics.</summary>
    public static class UHPAObstaclePerception
    {
        public const int Samples = 16;

        public static bool TryFindSpan(in FixedList512Bytes<UHPAGroundHit> samples, float3 start,
            float3 direction, float spacing, float3 planePoint, float3 planeNormal, float tolerance,
            out UHPAObstacleSpan span)
        {
            span = default;
            if (samples.Length == 0 || spacing <= 0f || planeNormal.y <= 1e-3f) return false;
            // A departing foot can still be on the previous support while the controller has
            // entered an incline. Its floor is not a raised obstacle above that new tangent.
            if (math.abs(start.y - PlaneHeight(start, planePoint, planeNormal)) > tolerance) return false;
            int first = -1, last = -1;
            float peak = 0f;
            for (int k = 0; k < samples.Length; k++)
            {
                var hit = samples[k];
                // A missing ray cannot establish either an obstacle edge or safe landing beyond it.
                if (hit.Valid == 0) return false;
                float elevation = hit.Point.y - PlaneHeight(hit.Point, planePoint, planeNormal);
                if (elevation < -tolerance) return false;
                if (elevation > tolerance)
                {
                    if (first < 0) first = k;
                    last = k;
                    peak = math.max(peak, elevation);
                }
                else if (first >= 0)
                {
                    // Each edge lies somewhere in the adjacent sample interval. Reserve that whole
                    // interval rather than promising a landing against an unseen vertical face.
                    float3 near = start + direction * (first * spacing);
                    float3 far = start + direction * ((last + 2) * spacing);
                    near.y = PlaneHeight(near, planePoint, planeNormal);
                    far.y = PlaneHeight(far, planePoint, planeNormal);
                    span = new UHPAObstacleSpan { Valid = 1, Near = near, Far = far,
                        Height = peak, EdgeResolution = spacing, Normal = -direction };
                    return true;
                }
            }
            // A stair, platform or rising ground has no confirmed return to the supporting plane.
            return false;
        }

        /// <summary>Refine two conservative edge intervals using eight samples per edge.
        /// Missing data or loss of either floor/raised bracket preserves the accepted span.</summary>
        public static UHPAObstacleSpan RefineSpan(in FixedList512Bytes<UHPAGroundHit> samples,
            in UHPAObstacleSpan initialSpan, float3 planePoint, float3 planeNormal, float tolerance)
        {
            const int edgeSamples = Samples / 2;
            if (initialSpan.Valid == 0 || initialSpan.EdgeResolution <= 0f
                || samples.Length != Samples || planeNormal.y <= 1e-3f) return initialSpan;
            int nearFloor = -1, nearRaised = -1, farRaised = -1, farFloor = -1;
            float peak = initialSpan.Height;
            for (int k = 0; k < Samples; k++)
            {
                var hit = samples[k];
                if (hit.Valid == 0) return initialSpan;
                float elevation = hit.Point.y - PlaneHeight(hit.Point, planePoint, planeNormal);
                if (!math.isfinite(elevation) || elevation < -tolerance) return initialSpan;
                peak = math.max(peak, elevation);
                bool raised = elevation > tolerance;
                if (k < edgeSamples)
                {
                    if (raised)
                    {
                        if (nearRaised < 0) nearRaised = k;
                    }
                    else
                    {
                        if (nearRaised >= 0) return initialSpan;
                        nearFloor = k;
                    }
                }
                else if (raised)
                {
                    if (farFloor >= 0) return initialSpan;
                    farRaised = k;
                }
                else if (farFloor < 0) farFloor = k;
            }
            if (nearFloor < 0 || nearRaised < 0 || farRaised < 0 || farFloor < 0)
                return initialSpan;
            float3 direction = math.normalizesafe((initialSpan.Far - initialSpan.Near) * new float3(1, 0, 1));
            float3 near = samples[nearFloor].Point, far = samples[farFloor].Point;
            if (math.dot(near - initialSpan.Near, direction) < -tolerance
                || math.dot(initialSpan.Far - far, direction) < -tolerance
                || math.dot(far - near, direction) <= 0f) return initialSpan;
            near.y = PlaneHeight(near, planePoint, planeNormal);
            far.y = PlaneHeight(far, planePoint, planeNormal);
            var refined = initialSpan;
            refined.Near = near;
            refined.Far = far;
            refined.Height = peak;
            refined.EdgeResolution = initialSpan.EdgeResolution / (edgeSamples - 1f);
            return refined;
        }

        /// <summary>A high ray may see the third riser of an otherwise passable stair flight.
        /// Suppress it only when the intervening supports and the rise at the face are proved by
        /// the same lookahead scan; a low isolated bump followed by a wall is still blocked.</summary>
        public static bool FaceContinuesPassableRise(in FixedList512Bytes<UHPAGroundHit> samples,
            float3 start, float3 direction, in UHPAGroundHit face, float3 planePoint,
            float3 planeNormal, float stepLimit, float tolerance)
        {
            if (face.Valid == 0 || planeNormal.y <= 1e-3f || stepLimit <= 0f) return false;
            float faceDistance = math.dot((face.Point - start).xz, direction.xz);
            if (faceDistance <= 0f) return false;
            float previous = 0f;
            for (int k = 0; k < samples.Length; k++)
            {
                var hit = samples[k];
                if (hit.Valid == 0) return false;
                float elevation = hit.Point.y - PlaneHeight(hit.Point, planePoint, planeNormal);
                if (elevation < previous - tolerance || elevation - previous > stepLimit + tolerance)
                    return false;
                float distance = math.dot((hit.Point - start).xz, direction.xz);
                if (distance >= faceDistance)
                {
                    // A wall behind an otherwise low platform must not inherit the platform's
                    // passability. Observe the top on the far side of this particular face too.
                    float faceElevation = face.Point.y - PlaneHeight(face.Point, planePoint, planeNormal);
                    return elevation >= faceElevation - tolerance;
                }
                previous = elevation;
            }
            return false;
        }

        public static float PlaneHeight(float3 point, float3 planePoint, float3 planeNormal)
            => planePoint.y - math.dot((point - planePoint).xz, planeNormal.xz) / math.max(planeNormal.y, 1e-3f);
    }
}
