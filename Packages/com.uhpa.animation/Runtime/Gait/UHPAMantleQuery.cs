using System.Collections.Generic;
using UHPA.Baked;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Gait
{
    /// <summary>Mantle height class (terrain spec §6b). Δh is the edge height above the support foot.</summary>
    public enum UHPAMantleClass : byte
    {
        None,
        /// <summary>0.5–0.88 L: one palm on the edge, the lead foot straight onto the top.</summary>
        StepUp,
        /// <summary>0.88 L – 0.69 H: both palms, press up, the lead foot onto the top.</summary>
        Press,
        /// <summary>0.69–0.82 H: both palms, pull and press, the lead knee first, then the foot.</summary>
        PullPress
    }

    /// <summary>Why a mantle query was rejected (terrain spec §6b). None when allowed.</summary>
    public enum UHPAMantleReason : byte
    {
        None, NoFace, NoTop, TooLow, TooHigh, TopTooSteep, TopTooShallow, NoHeadroom, NotFacing, LedgeMoving,
        HandsOccupied, Airborne
    }

    /// <summary>One probe line: from Origin along the unit Direction for Length metres.</summary>
    public struct UHPAMantleRay
    {
        public float3 Origin;
        public float3 Direction;
        public float Length;
    }

    /// <summary>A probe answer. Blocked: the ray started inside geometry (for a down ray over the top this
    /// means the ledge is taller than the probe origin, i.e. too high).</summary>
    public struct UHPAMantleHit
    {
        public float3 Point;
        public float3 Normal;
        public byte Valid;
        public byte Blocked;
    }

    /// <summary>What the controller knows when the mantle button is pressed.</summary>
    public struct UHPAMantleQueryInput
    {
        /// <summary>Ground under the body (world); Δh is measured from its height.</summary>
        public float3 SupportPoint;
        public float3 RootPosition;
        /// <summary>Yaw-only root rotation; its forward is where the body looks for a ledge.</summary>
        public quaternion RootRotation;
        /// <summary>Controller capsule radius (metres): the root keeps it from the face while rising.</summary>
        public float CapsuleRadius;
        /// <summary>Planar root velocity at the press (m/s): a mantle from walking keeps its momentum.</summary>
        public float3 Velocity;
        public byte Grounded;
        public byte LeftHandHeld, RightHandHeld;
    }

    /// <summary>Stage A answers: the forward rays (heights in <see cref="UHPAMantleQuery.FaceRayHeight"/>).</summary>
    public struct UHPAMantleFaceHits
    {
        public UHPAMantleHit Ray0, Ray1, Ray2, Ray3;

        public UHPAMantleHit this[int index]
        {
            get => index == 0 ? Ray0 : index == 1 ? Ray1 : index == 2 ? Ray2 : Ray3;
            set { if (index == 0) Ray0 = value; else if (index == 1) Ray1 = value; else if (index == 2) Ray2 = value; else Ray3 = value; }
        }
    }

    /// <summary>Stage B answers: down rays over the top (centre, left and right hand spots, stand point) and
    /// the upward headroom ray at the stand point. LedgeMotion: how far (metres) the ledge moved between the
    /// two probe stages (0 for static geometry).</summary>
    public struct UHPAMantleTopHits
    {
        public UHPAMantleHit Centre, Left, Right, Stand, Headroom;
        public float LedgeMotion;

        public UHPAMantleHit this[int index]
        {
            get => index == 0 ? Centre : index == 1 ? Left : index == 2 ? Right : index == 3 ? Stand : Headroom;
            set
            {
                if (index == 0) Centre = value; else if (index == 1) Left = value; else if (index == 2) Right = value;
                else if (index == 3) Stand = value; else Headroom = value;
            }
        }
    }

    /// <summary>The face found by stage A, in the ledge frame: Into points horizontally into the ledge, Right
    /// along the edge. Distance: horizontal distance from the root to the face plane.</summary>
    public struct UHPAMantleFace
    {
        public byte Valid;
        public float3 Point, Normal, Into, Right;
        public float Distance;
        /// <summary>Index of the lowest forward ray that hit the face.</summary>
        public int Ray;
    }

    /// <summary>Query result (terrain spec §6b). Points are world metres; the palm points lie on the top.</summary>
    public struct UHPAMantleResult
    {
        public byte Allowed;
        public UHPAMantleReason Reason;
        public UHPAMantleClass Class;
        /// <summary>Δh: top height above the support point (metres).</summary>
        public float Height;
        /// <summary>Edge point on the centre line, at the top height.</summary>
        public float3 EdgePoint;
        public float3 FaceNormal, TopNormal;
        public float3 Into, Right;
        public float3 LeftPalm, RightPalm;
        /// <summary>Where the root stands on the top when the mantle ends.</summary>
        public float3 StandPoint;
        public float FaceDistance;
    }

    /// <summary>
    /// Ledge check for the mantle (terrain spec §6b), run once per button press, never every frame. Two
    /// probe stages (stage B is laid out from the face stage A found); every ray goes through the host's
    /// shared <see cref="UHPASurfaceQueryBatch"/> (see <see cref="UHPAMantleProbes"/>). The functions here are
    /// pure: ray layout and evaluation from given hits, so analytic geometry can test them.
    /// <para>All sizes are fractions of the body height H and leg reach L. World up is +Y.</para>
    /// </summary>
    public static class UHPAMantleQuery
    {
        public const int FaceRayCount = 4, TopRayCount = 5;
        /// <summary>Shoulder height cap (decision 8 Nov 2026): Δh above 0.82 H is TooHigh.</summary>
        public const float MaximumHeightFraction = .82f;
        /// <summary>Below 0.5 L the normal gait steps over (terrain §3): TooLow.</summary>
        public const float MinimumLegFraction = .5f;
        /// <summary>Warren 1984: steps above ~0.88 L are not taken as a plain step.</summary>
        public const float StepUpLegFraction = .88f;
        /// <summary>Hypothesis (ALS switches low to high mantle near this height).</summary>
        public const float PressHeightFraction = .69f;
        /// <summary>Hand spots ±0.13 H from the centre line (palms ≈ 0.26 H apart; spec hypothesis).</summary>
        public const float HandSpreadFraction = .13f;
        /// <summary>Hand length 0.108 H (Drillis &amp; Contini 1966). Palms sit half a palm inside the edge.</summary>
        public const float HandLengthFraction = .108f;
        public const float MaximumTopSlopeDegrees = 35f;
        /// <summary>Hand and stand heights must agree with the centre within 0.02 L.</summary>
        public const float HeightToleranceFraction = .02f;
        /// <summary>Hypothesis: more than 45° between facing and the face normal is NotFacing.</summary>
        public const float MaximumFacingDegrees = 45f;
        /// <summary>Hypothesis: a face tilted more than 30° from vertical is not a ledge face.</summary>
        public const float MaximumFaceTiltDegrees = 30f;
        /// <summary>Hypothesis: forward rays reach this far beyond the capsule (fraction of L).</summary>
        public const float FaceReachFraction = .5f;
        /// <summary>Hypothesis: the ledge may move at most 0.005 L between the two probe stages.</summary>
        public const float LedgeMotionFraction = .005f;
        /// <summary>Hypothesis: margin added to the stand depth (fraction of L).</summary>
        public const float StandMarginFraction = .02f;

        /// <summary>Forward ray heights above the support point. The spec's 0.3 / 0.55 / 0.75 H plus one at
        /// 0.4 L so the step-up class (from 0.5 L ≈ 0.24 H) has a face to find.</summary>
        public static float FaceRayHeight(in UHPABodyData body, int index)
            => index == 0 ? .4f * body.MinimumLegReach : index == 1 ? .3f * body.Height : index == 2 ? .55f * body.Height : .75f * body.Height;

        public static float HalfPalm(in UHPABodyData body) => .5f * HandLengthFraction * body.Height;

        /// <summary>Stand depth inside the edge: at least one foot length and one capsule radius.</summary>
        public static float StandDepth(in UHPABodyData body, in UHPAGaitSettings s, float capsuleRadius)
        {
            float margin = StandMarginFraction * body.MinimumLegReach;
            float depth = math.max(s.FootLengthHeightFraction * body.Height, capsuleRadius) + margin;
            // Imported models may have a torso origin and negative foot depth. Probe the point where
            // the complete calibrated neutral footprint actually fits, so planning cannot land farther
            // into the top than the stand/headroom probes validated.
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                for (int point = 0; point < 4; point++)
                    depth = math.max(depth, -leg.EndReference.z
                        - FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point).z + margin);
            }
            return depth;
        }

        private static float3 Forward(quaternion rotation)
        {
            float3 f = math.mul(rotation, new float3(0, 0, 1));
            f.y = 0f;
            return math.normalizesafe(f, new float3(0, 0, 1));
        }

        /// <summary>Stage A: forward rays from the root axis along the facing.</summary>
        public static UHPAMantleRay FaceRay(in UHPABodyData body, in UHPAMantleQueryInput input, int index)
        {
            float3 origin = input.RootPosition;
            origin.y = input.SupportPoint.y + FaceRayHeight(body, index);
            return new UHPAMantleRay
            {
                Origin = origin, Direction = Forward(input.RootRotation),
                Length = math.max(input.CapsuleRadius, 0f) + FaceReachFraction * body.MinimumLegReach
            };
        }

        /// <summary>The face from stage A: the lowest forward ray that hit a near-vertical surface.</summary>
        public static UHPAMantleFace Face(in UHPAMantleQueryInput input, in UHPAMantleFaceHits hits)
        {
            float minimumHorizontal = math.cos(math.radians(MaximumFaceTiltDegrees));
            for (int k = 0; k < FaceRayCount; k++)
            {
                var hit = hits[k];
                if (hit.Valid == 0) continue;
                float3 n = math.normalizesafe(hit.Normal);
                float3 horizontal = new float3(n.x, 0, n.z);
                if (math.length(horizontal) < minimumHorizontal) continue;
                float3 into = -math.normalize(horizontal);
                float3 offset = hit.Point - input.RootPosition;
                return new UHPAMantleFace
                {
                    Valid = 1, Point = hit.Point, Normal = n, Into = into,
                    Right = math.normalize(math.cross(new float3(0, 1, 0), into)),
                    Distance = math.dot(new float3(offset.x, 0, offset.z), into), Ray = k
                };
            }
            return default;
        }

        /// <summary>Edge point on the centre line at the support height (stage B layout).</summary>
        public static float3 EdgeBase(in UHPAMantleQueryInput input, in UHPAMantleFace face)
        {
            float3 e = input.RootPosition + face.Into * face.Distance;
            e.y = input.SupportPoint.y;
            return e;
        }

        private static float DownOriginHeight(in UHPABodyData body)
            => MaximumHeightFraction * body.Height + .15f * body.MinimumLegReach;

        /// <summary>Stage B: 0 centre, 1 left hand, 2 right hand, 3 stand (down rays from just above the
        /// height cap to 0.3 L), 4 headroom (up from the same height at the stand point, one body height).</summary>
        public static UHPAMantleRay TopRay(in UHPABodyData body, in UHPAGaitSettings s, in UHPAMantleQueryInput input,
            in UHPAMantleFace face, int index)
        {
            float3 edge = EdgeBase(input, face);
            float top = DownOriginHeight(body);
            float3 spot = index == 3 || index == 4
                ? edge + face.Into * StandDepth(body, s, input.CapsuleRadius)
                : edge + face.Into * HalfPalm(body)
                    + face.Right * (index == 1 ? -1f : index == 2 ? 1f : 0f) * HandSpreadFraction * body.Height;
            spot.y += top;
            if (index == 4)
                return new UHPAMantleRay { Origin = spot, Direction = new float3(0, 1, 0), Length = body.Height };
            return new UHPAMantleRay
            {
                Origin = spot, Direction = new float3(0, -1, 0),
                Length = top - .3f * body.MinimumLegReach
            };
        }

        public static UHPAMantleClass Classify(in UHPABodyData body, float height)
        {
            float l = body.MinimumLegReach, h = body.Height;
            if (height <= MinimumLegFraction * l || height > MaximumHeightFraction * h) return UHPAMantleClass.None;
            if (height <= StepUpLegFraction * l) return UHPAMantleClass.StepUp;
            return height <= PressHeightFraction * h ? UHPAMantleClass.Press : UHPAMantleClass.PullPress;
        }

        private static float SlopeDegrees(float3 normal) => math.degrees(math.acos(math.clamp(math.normalizesafe(normal).y, -1f, 1f)));

        /// <summary>Evaluate both stages. Pure: the same answers give the same result.</summary>
        public static UHPAMantleResult Evaluate(in UHPABodyData body, in UHPAGaitSettings s, in UHPAMantleQueryInput input,
            in UHPAMantleFaceHits faceHits, in UHPAMantleTopHits topHits)
        {
            var result = new UHPAMantleResult();
            if (input.Grounded == 0) return Reject(ref result, UHPAMantleReason.Airborne);
            if (input.LeftHandHeld != 0 && input.RightHandHeld != 0) return Reject(ref result, UHPAMantleReason.HandsOccupied);
            var face = Face(input, faceHits);
            if (face.Valid == 0) return Reject(ref result, UHPAMantleReason.NoFace);
            result.FaceNormal = face.Normal;
            result.Into = face.Into;
            result.Right = face.Right;
            result.FaceDistance = face.Distance;
            float3 facing = Forward(input.RootRotation);
            if (math.degrees(math.acos(math.clamp(math.dot(facing, face.Into), -1f, 1f))) > MaximumFacingDegrees)
                return Reject(ref result, UHPAMantleReason.NotFacing);
            var centre = topHits.Centre;
            float l = body.MinimumLegReach;
            // A down ray starting inside the ledge: the top is above the probe origin (over the cap).
            if (centre.Blocked != 0) return Reject(ref result, UHPAMantleReason.TooHigh);
            if (centre.Valid == 0)
            {
                // Nothing under the centre spot but the highest forward ray still hits the face: taller than
                // the probes reach. Otherwise there is no top (a thin wall, or the face ends below 0.3 L).
                return Reject(ref result, faceHits[FaceRayCount - 1].Valid != 0 ? UHPAMantleReason.TooHigh : UHPAMantleReason.NoTop);
            }
            float topY = centre.Point.y;
            result.Height = topY - input.SupportPoint.y;
            result.TopNormal = math.normalizesafe(centre.Normal, new float3(0, 1, 0));
            float3 edge = EdgeBase(input, face);
            edge.y = topY;
            result.EdgePoint = edge;
            if (result.Height > MaximumHeightFraction * body.Height) return Reject(ref result, UHPAMantleReason.TooHigh);
            if (result.Height <= MinimumLegFraction * l) return Reject(ref result, UHPAMantleReason.TooLow);
            result.Class = Classify(body, result.Height);
            float tolerance = HeightToleranceFraction * l;
            if (SlopeDegrees(centre.Normal) > MaximumTopSlopeDegrees) return Reject(ref result, UHPAMantleReason.TopTooSteep);
            for (int k = 1; k <= 2; k++)
            {
                var hand = topHits[k];
                if (hand.Blocked != 0 || hand.Valid == 0 || math.abs(hand.Point.y - topY) > tolerance
                    || SlopeDegrees(hand.Normal) > MaximumTopSlopeDegrees)
                    return Reject(ref result, UHPAMantleReason.TopTooSteep);
            }
            var stand = topHits.Stand;
            if (stand.Blocked != 0 || (stand.Valid != 0 && stand.Point.y > topY + tolerance))
                return Reject(ref result, UHPAMantleReason.NoHeadroom);
            if (stand.Valid == 0 || stand.Point.y < topY - tolerance || SlopeDegrees(stand.Normal) > MaximumTopSlopeDegrees)
                return Reject(ref result, UHPAMantleReason.TopTooShallow);
            // Headroom: nothing within one body height over the stand point.
            var head = topHits.Headroom;
            if (head.Blocked != 0 || (head.Valid != 0 && head.Point.y < topY + body.Height))
                return Reject(ref result, UHPAMantleReason.NoHeadroom);
            // Forward rays above the top that hit near the edge: something overhangs the stand space.
            float standDepth = StandDepth(body, s, input.CapsuleRadius);
            for (int k = 0; k < FaceRayCount; k++)
            {
                var hit = faceHits[k];
                if (hit.Valid == 0 || FaceRayHeight(body, k) + input.SupportPoint.y <= topY + tolerance) continue;
                float3 offset = hit.Point - input.RootPosition;
                if (math.dot(new float3(offset.x, 0, offset.z), face.Into) < face.Distance + standDepth + input.CapsuleRadius)
                    return Reject(ref result, UHPAMantleReason.NoHeadroom);
            }
            if (topHits.LedgeMotion > LedgeMotionFraction * l) return Reject(ref result, UHPAMantleReason.LedgeMoving);
            if ((input.LeftHandHeld != 0 || input.RightHandHeld != 0) && result.Class != UHPAMantleClass.StepUp)
                return Reject(ref result, UHPAMantleReason.HandsOccupied);
            result.LeftPalm = topHits.Left.Point;
            result.RightPalm = topHits.Right.Point;
            result.StandPoint = stand.Point;
            result.Allowed = 1;
            result.Reason = UHPAMantleReason.None;
            return result;
        }

        private static UHPAMantleResult Reject(ref UHPAMantleResult result, UHPAMantleReason reason)
        {
            result.Allowed = 0;
            result.Reason = reason;
            if (reason != UHPAMantleReason.TopTooSteep && reason != UHPAMantleReason.TopTooShallow
                && reason != UHPAMantleReason.NoHeadroom && reason != UHPAMantleReason.LedgeMoving
                && reason != UHPAMantleReason.HandsOccupied)
                result.Class = UHPAMantleClass.None;
            return result;
        }
    }

    /// <summary>
    /// Host-side mantle probes for one body (terrain spec §6b): call <see cref="Request"/> on the button press,
    /// then in the host's usual batch frame <see cref="Collect"/> before Schedule and <see cref="Read"/> after
    /// Complete. Stage A (4 forward rays) and stage B (5 rays laid out from the face) run on two consecutive
    /// frames; then <see cref="TryTakeResult"/> returns the result once. Nothing is queued otherwise.
    /// <para>Batch capacity: add <see cref="MaximumProbes"/> per body.</para>
    /// </summary>
    public sealed class UHPAMantleProbes
    {
        public const int MaximumProbes = UHPAMantleQuery.TopRayCount;
        private readonly IReadOnlyList<Collider> selfColliders;
        private readonly int[] slots = new int[MaximumProbes];
        private int owner, stage, collectedStage;
        private UHPAMantleQueryInput input;
        private UHPAMantleFaceHits faceHits;
        private UHPAMantleTopHits topHits;
        private UHPAMantleFace face;
        private UHPAMantleResult result;
        private bool hasResult;
        private ulong faceFrame;
        private Vector3 faceFramePosition;
        private Quaternion faceFrameRotation;

        /// <param name="selfColliders">The body's own colliders, ignored by its probes (may be null).</param>
        public UHPAMantleProbes(IReadOnlyList<Collider> selfColliders = null) => this.selfColliders = selfColliders;

        /// <summary>True from Request until the result is ready.</summary>
        public bool Pending => stage != 0;

        /// <summary>Start a query (button press). Any query in flight is replaced.</summary>
        public void Request(in UHPAMantleQueryInput query)
        {
            input = query;
            stage = 1;
            hasResult = false;
            faceHits = default;
            topHits = default;
        }

        public void Collect(UHPASurfaceQueryBatch batch, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            collectedStage = 0;
            if (stage == 0) return;
            if (owner == 0) owner = batch.RegisterOwner(selfColliders);
            int count = stage == 1 ? UHPAMantleQuery.FaceRayCount : UHPAMantleQuery.TopRayCount;
            for (int k = 0; k < count; k++)
            {
                var ray = stage == 1 ? UHPAMantleQuery.FaceRay(body, input, k) : UHPAMantleQuery.TopRay(body, settings, input, face, k);
                slots[k] = batch.Add(owner, Request(ray));
            }
            collectedStage = stage;
        }

        public void Read(UHPASurfaceQueryBatch batch, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            if (collectedStage == 0 || collectedStage != stage) return;
            if (stage == 1)
            {
                for (int k = 0; k < UHPAMantleQuery.FaceRayCount; k++) faceHits[k] = Hit(batch, slots[k], out _);
                face = UHPAMantleQuery.Face(input, faceHits);
                faceFrame = 0;
                if (face.Valid != 0)
                {
                    Hit(batch, slots[face.Ray], out var frame);
                    faceFrame = frame.Id;
                    faceFramePosition = frame.Pose.position;
                    faceFrameRotation = frame.Pose.rotation;
                }
                // No face: stage B has nothing to look at, evaluate now.
                if (face.Valid == 0 || input.Grounded == 0) Finish(body, settings);
                else stage = 2;
            }
            else
            {
                for (int k = 0; k < UHPAMantleQuery.TopRayCount; k++)
                {
                    topHits[k] = Hit(batch, slots[k], out var frame);
                    // Ledge motion between the stages: the face and the top are usually one collider.
                    if (k == 0 && topHits.Centre.Valid != 0 && frame.Id != 0 && frame.Id == faceFrame)
                        topHits.LedgeMotion = Vector3.Distance(frame.Pose.position, faceFramePosition)
                            + Quaternion.Angle(frame.Pose.rotation, faceFrameRotation) * Mathf.Deg2Rad * body.Height;
                }
                Finish(body, settings);
            }
        }

        /// <summary>The finished query, once.</summary>
        public bool TryTakeResult(out UHPAMantleResult value)
        {
            value = result;
            if (!hasResult) return false;
            hasResult = false;
            return true;
        }

        private void Finish(in UHPABodyData body, in UHPAGaitSettings settings)
        {
            result = UHPAMantleQuery.Evaluate(body, settings, input, faceHits, topHits);
            hasResult = true;
            stage = 0;
        }

        private static SupportProbeRequest Request(in UHPAMantleRay ray)
            => new SupportProbeRequest(ray.Origin, ray.Origin, Quaternion.identity, Vector3.zero, -(Vector3)ray.Direction,
                0f, ray.Length, 0f, ray.Length * 1.01f + 1e-3f, 90f);

        private static UHPAMantleHit Hit(UHPASurfaceQueryBatch batch, int slot, out SupportFrame frame)
        {
            frame = default;
            var probe = batch.GetResult(slot);
            if (probe.Failure == SupportProbeFailure.OriginObstructed) return new UHPAMantleHit { Blocked = 1 };
            if (!probe.Succeeded) return default;
            frame = probe.Hit.Frame;
            return new UHPAMantleHit { Point = probe.Hit.Point, Normal = probe.Hit.Normal, Valid = 1 };
        }
    }
}
