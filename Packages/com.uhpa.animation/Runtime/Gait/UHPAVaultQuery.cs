using System.Collections.Generic;
using UHPA.Baked;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Gait
{
    /// <summary>Why a vault query was rejected (docs/uhpa/specs/vault.md). None when allowed. TooLow: the gait
    /// steps over; TooDeep and TooHigh: a mantle's job; TooSlow: a walk does not vault.</summary>
    public enum UHPAVaultReason : byte
    {
        None, NoFace, NoTop, TooLow, TooHigh, TooDeep, TooNarrow, TopTooSteep, NoLanding, NoHeadroom, NotFacing,
        TooSlow, HandsOccupied, Airborne, InvalidInput
    }

    /// <summary>What the controller knows when it looks for an obstacle to vault (running).</summary>
    public struct UHPAVaultQueryInput
    {
        /// <summary>Ground under the body (world); heights are measured from it.</summary>
        public float3 SupportPoint;
        public float3 RootPosition;
        /// <summary>Yaw-only root rotation; its forward is where the body looks for an obstacle.</summary>
        public quaternion RootRotation;
        public float CapsuleRadius;
        /// <summary>Planar root velocity (m/s): the probe reach grows with it, and a walk does not vault.</summary>
        public float3 Velocity;
        public byte Grounded;
        public byte LeftHandHeld, RightHandHeld;
    }

    /// <summary>Stage B answers: down rays over the top (centre, left and right palm spots), the backward ray that
    /// finds the back face, the down ray onto the landing floor and the forward headroom ray.</summary>
    public struct UHPAVaultTopHits
    {
        public UHPAMantleHit Centre, Left, Right, Back, Landing, Headroom;

        public UHPAMantleHit this[int index]
        {
            get => index == 0 ? Centre : index == 1 ? Left : index == 2 ? Right : index == 3 ? Back : index == 4 ? Landing : Headroom;
            set
            {
                if (index == 0) Centre = value; else if (index == 1) Left = value; else if (index == 2) Right = value;
                else if (index == 3) Back = value; else if (index == 4) Landing = value; else Headroom = value;
            }
        }
    }

    /// <summary>Query result. The obstacle goes into <see cref="UHPAVaultCommand"/> when allowed.</summary>
    public struct UHPAVaultResult
    {
        public byte Allowed;
        public UHPAVaultReason Reason;
        public UHPAVaultObstacle Obstacle;
        /// <summary>Horizontal distance from the root to the front face (metres).</summary>
        public float FaceDistance;
    }

    /// <summary>
    /// Thin-obstacle check for the vault (docs/uhpa/specs/vault.md), inspired by the UE5 Game Animation Sample
    /// traversal check: a forward probe whose reach grows with speed finds the front face, then the top, the
    /// obstacle depth (back face) and the floor behind it. Thin (profile depth limit) and between 0.5 L and the profile height limit
    /// high, approached at a run: vault; deeper or higher: the mantle's; lower: the gait steps over. The forward
    /// rays and the face are the mantle's (<see cref="UHPAMantleQuery"/>); every ray goes through the host's
    /// shared batch (<see cref="UHPAVaultProbes"/>). Pure functions: analytic boxes can test them.
    /// </summary>
    public static class UHPAVaultQuery
    {
        public const int FaceRayCount = UHPAMantleQuery.FaceRayCount, TopRayCount = 6;
        /// <summary>Below 0.5 L the gait steps over (terrain §3), as for the mantle.</summary>
        public const float MinimumLegFraction = UHPAMantleQuery.MinimumLegFraction;
        /// <summary>Palm spots ±0.13 H from the centre line (shoulder breadth 0.259 H, Drillis &amp; Contini).</summary>
        public const float HandSpreadFraction = UHPAMantleQuery.HandSpreadFraction;
        public const float MaximumTopSlopeDegrees = UHPAMantleQuery.MaximumTopSlopeDegrees;
        public const float HeightToleranceFraction = UHPAMantleQuery.HeightToleranceFraction;
        public const float MaximumFacingDegrees = UHPAMantleQuery.MaximumFacingDegrees;
        /// <summary>Headroom ray height (fraction of H) and reach past the deepest back face (fraction of L): the
        /// head passes about a body height up over a high obstacle.</summary>
        public const float HeadroomHeightFraction = 1f, HeadroomReachFraction = 1f;

        private static float3 Forward(quaternion rotation)
        {
            float3 f = math.mul(rotation, new float3(0, 0, 1));
            f.y = 0f;
            return math.normalizesafe(f, new float3(0, 0, 1));
        }

        private static UHPAMantleQueryInput Mantle(in UHPAVaultQueryInput input) => new UHPAMantleQueryInput
        {
            SupportPoint = input.SupportPoint, RootPosition = input.RootPosition, RootRotation = input.RootRotation,
            CapsuleRadius = input.CapsuleRadius, Velocity = input.Velocity, Grounded = input.Grounded,
            LeftHandHeld = input.LeftHandHeld, RightHandHeld = input.RightHandHeld
        };

        private static float Speed(in UHPAVaultQueryInput input)
            => math.max(0f, math.dot(new float3(input.Velocity.x, 0, input.Velocity.z), Forward(input.RootRotation)));

        /// <summary>Stage A: the mantle's forward rays, reaching the profile-controlled speed-dependent distance past the capsule.</summary>
        public static UHPAMantleRay FaceRay(in UHPABodyData body, in UHPAGaitSettings s, in UHPAVaultQueryInput input, int index)
        {
            var ray = UHPAMantleQuery.FaceRay(body, Mantle(input), index);
            ray.Length = math.max(input.CapsuleRadius, 0f) + VaultCycle.Lookahead(body, s, Speed(input));
            return ray;
        }

        public static UHPAMantleFace Face(in UHPAVaultQueryInput input, in UHPAMantleFaceHits hits)
            => UHPAMantleQuery.Face(Mantle(input), hits);

        private static float DownOriginHeight(in UHPABodyData body, in UHPAGaitSettings s)
            => s.VaultMaximumHeightFraction * body.Height + .15f * body.MinimumLegReach;

        private static float MaximumDepth(in UHPABodyData body, in UHPAGaitSettings s) => s.VaultMaximumDepthFraction * body.Height;

        /// <summary>Stage B: 0 centre, 1 left palm, 2 right palm (down rays half a palm inside the edge), 3 back face
        /// (backward, from just past the deepest vaultable depth at the face ray's height), 4 landing floor (down,
        /// past the deepest back face), 5 headroom (forward at a body height, over the obstacle).</summary>
        public static UHPAMantleRay TopRay(in UHPABodyData body, in UHPAGaitSettings s, in UHPAVaultQueryInput input, in UHPAMantleFace face, int index)
        {
            float l = body.MinimumLegReach;
            float3 edge = input.RootPosition + face.Into * face.Distance;
            edge.y = input.SupportPoint.y;
            float top = DownOriginHeight(body, s);
            float maximum = MaximumDepth(body, s);
            if (index == 3)
            {
                float reach = maximum + .02f * l;
                float3 origin = edge + face.Into * reach;
                origin.y += UHPAMantleQuery.FaceRayHeight(body, face.Ray);
                return new UHPAMantleRay { Origin = origin, Direction = -face.Into, Length = reach };
            }
            if (index == 5)
            {
                float3 origin = input.RootPosition;
                origin.y = input.SupportPoint.y + HeadroomHeightFraction * body.Height;
                return new UHPAMantleRay { Origin = origin, Direction = face.Into, Length = face.Distance + maximum + HeadroomReachFraction * l };
            }
            float3 spot = index == 4
                ? edge + face.Into * (maximum + s.VaultLandingProbeFraction * l)
                : edge + face.Into * UHPAMantleQuery.HalfPalm(body) + face.Right * (index == 1 ? -1f : index == 2 ? 1f : 0f) * HandSpreadFraction * body.Height;
            spot.y += top;
            float bottom = index == 4 ? -(s.VaultLandingStepFraction + .25f) * l : .3f * l;
            return new UHPAMantleRay { Origin = spot, Direction = new float3(0, -1, 0), Length = top - bottom };
        }

        private static float SlopeDegrees(float3 normal) => math.degrees(math.acos(math.clamp(math.normalizesafe(normal).y, -1f, 1f)));

        /// <summary>Evaluate both stages. Pure: the same answers give the same result.</summary>
        public static UHPAVaultResult Evaluate(in UHPABodyData body, in UHPAGaitSettings s, in UHPAVaultQueryInput input,
            in UHPAMantleFaceHits faceHits, in UHPAVaultTopHits topHits)
        {
            var result = new UHPAVaultResult();
            float l = body.MinimumLegReach;
            if (!math.all(math.isfinite(input.RootPosition)) || !math.all(math.isfinite(input.SupportPoint))
                || !math.all(math.isfinite(input.Velocity)) || !math.all(math.isfinite(input.RootRotation.value))
                || math.lengthsq(input.RootRotation.value) < 1e-6f || !math.isfinite(input.CapsuleRadius))
                return Reject(ref result, UHPAVaultReason.InvalidInput);
            for (int k = 0; k < FaceRayCount; k++)
                if (!FiniteHit(faceHits[k])) return Reject(ref result, UHPAVaultReason.InvalidInput);
            for (int k = 0; k < TopRayCount; k++)
                if (!FiniteHit(topHits[k])) return Reject(ref result, UHPAVaultReason.InvalidInput);
            if (input.Grounded == 0) return Reject(ref result, UHPAVaultReason.Airborne);
            var face = Face(input, faceHits);
            if (face.Valid == 0) return Reject(ref result, UHPAVaultReason.NoFace);
            result.FaceDistance = face.Distance;
            if (math.degrees(math.acos(math.clamp(math.dot(Forward(input.RootRotation), face.Into), -1f, 1f))) > MaximumFacingDegrees)
                return Reject(ref result, UHPAVaultReason.NotFacing);
            if (Speed(input) < VaultCycle.MinimumSpeed(body, s)) return Reject(ref result, UHPAVaultReason.TooSlow);
            var centre = topHits.Centre;
            if (centre.Blocked != 0) return Reject(ref result, UHPAVaultReason.TooHigh);
            if (centre.Valid == 0)
                return Reject(ref result, faceHits[FaceRayCount - 1].Valid != 0 ? UHPAVaultReason.TooHigh : UHPAVaultReason.NoTop);
            float topY = centre.Point.y;
            float height = topY - input.SupportPoint.y;
            if (height > s.VaultMaximumHeightFraction * body.Height) return Reject(ref result, UHPAVaultReason.TooHigh);
            if (height <= MinimumLegFraction * l) return Reject(ref result, UHPAVaultReason.TooLow);
            if (SlopeDegrees(centre.Normal) > MaximumTopSlopeDegrees) return Reject(ref result, UHPAVaultReason.TopTooSteep);
            float tolerance = HeightToleranceFraction * l;
            for (int k = 1; k <= 2; k++)
            {
                var hand = topHits[k];
                if (hand.Blocked != 0 || hand.Valid == 0) return Reject(ref result, UHPAVaultReason.TooNarrow);
                if (math.abs(hand.Point.y - topY) > tolerance || SlopeDegrees(hand.Normal) > MaximumTopSlopeDegrees)
                    return Reject(ref result, UHPAVaultReason.TopTooSteep);
            }
            // The back face: a backward ray from just past the deepest vaultable depth. Starting inside: deeper.
            var back = topHits.Back;
            if (back.Blocked != 0) return Reject(ref result, UHPAVaultReason.TooDeep);
            if (back.Valid == 0) return Reject(ref result, UHPAVaultReason.NoTop);
            float depth = math.dot(new float3(back.Point.x - face.Point.x, 0, back.Point.z - face.Point.z), face.Into);
            if (depth <= 1e-3f || math.dot(math.normalizesafe(back.Normal), face.Into) < math.cos(math.radians(UHPAMantleQuery.MaximumFaceTiltDegrees)))
                return Reject(ref result, UHPAVaultReason.NoTop);
            if (depth > MaximumDepth(body, s)) return Reject(ref result, UHPAVaultReason.TooDeep);
            var landing = topHits.Landing;
            if (landing.Blocked != 0 || landing.Valid == 0 || math.abs(landing.Point.y - input.SupportPoint.y) > s.VaultLandingStepFraction * l
                || SlopeDegrees(landing.Normal) > MaximumTopSlopeDegrees)
                return Reject(ref result, UHPAVaultReason.NoLanding);
            if (topHits.Headroom.Valid != 0 || topHits.Headroom.Blocked != 0) return Reject(ref result, UHPAVaultReason.NoHeadroom);
            float3 edge = input.RootPosition + face.Into * face.Distance;
            edge.y = topY;
            result.Obstacle = new UHPAVaultObstacle
            {
                Valid = 1, EdgePoint = edge, Into = face.Into, Right = face.Right,
                TopNormal = math.normalizesafe(centre.Normal, new float3(0, 1, 0)),
                Depth = depth, Height = height,
                FloorHeight = input.SupportPoint.y, BackFloorHeight = landing.Point.y
            };
            if (!VaultCycle.IsHurdle(result.Obstacle, body, s) && input.LeftHandHeld != 0 && input.RightHandHeld != 0)
                return Reject(ref result, UHPAVaultReason.HandsOccupied);
            result.Allowed = 1;
            result.Reason = UHPAVaultReason.None;
            return result;
        }

        private static bool FiniteHit(in UHPAMantleHit hit) => hit.Valid == 0
            || (math.all(math.isfinite(hit.Point)) && math.all(math.isfinite(hit.Normal))
                && math.lengthsq(hit.Normal) > 1e-6f);

        private static UHPAVaultResult Reject(ref UHPAVaultResult result, UHPAVaultReason reason)
        {
            result.Allowed = 0;
            result.Reason = reason;
            return result;
        }
    }

    /// <summary>
    /// Host-side vault probes for one body (docs/uhpa/specs/vault.md): call <see cref="Request"/> while running
    /// (each frame or on a button), then in the host's batch frame <see cref="Collect"/> before Schedule and
    /// <see cref="Read"/> after Complete. Stage A (4 forward rays) and stage B (6 rays laid out from the face) run
    /// on two consecutive frames; <see cref="TryTakeResult"/> then returns the result once.
    /// <para>Batch capacity: add <see cref="MaximumProbes"/> per body.</para>
    /// </summary>
    public sealed class UHPAVaultProbes
    {
        public const int MaximumProbes = UHPAVaultQuery.TopRayCount;
        private readonly IReadOnlyList<Collider> selfColliders;
        private readonly int[] slots = new int[MaximumProbes];
        private int owner, stage, collectedStage;
        private UHPAVaultQueryInput input;
        private UHPAMantleFaceHits faceHits;
        private UHPAVaultTopHits topHits;
        private UHPAMantleFace face;
        private UHPAVaultResult result;
        private bool hasResult;

        /// <param name="selfColliders">The body's own colliders, ignored by its probes (may be null).</param>
        public UHPAVaultProbes(IReadOnlyList<Collider> selfColliders = null) => this.selfColliders = selfColliders;

        /// <summary>True from Request until the result is ready.</summary>
        public bool Pending => stage != 0;

        /// <summary>Start a query. Any query in flight is replaced.</summary>
        public void Request(in UHPAVaultQueryInput query)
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
            int count = stage == 1 ? UHPAVaultQuery.FaceRayCount : UHPAVaultQuery.TopRayCount;
            for (int k = 0; k < count; k++)
            {
                var ray = stage == 1 ? UHPAVaultQuery.FaceRay(body, settings, input, k) : UHPAVaultQuery.TopRay(body, settings, input, face, k);
                slots[k] = batch.Add(owner, Request(ray));
            }
            collectedStage = stage;
        }

        public void Read(UHPASurfaceQueryBatch batch, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            if (collectedStage == 0 || collectedStage != stage) return;
            if (stage == 1)
            {
                for (int k = 0; k < UHPAVaultQuery.FaceRayCount; k++) faceHits[k] = Hit(batch, slots[k]);
                face = UHPAVaultQuery.Face(input, faceHits);
                if (face.Valid == 0 || input.Grounded == 0) Finish(body, settings);
                else stage = 2;
            }
            else
            {
                for (int k = 0; k < UHPAVaultQuery.TopRayCount; k++) topHits[k] = Hit(batch, slots[k]);
                Finish(body, settings);
            }
        }

        /// <summary>The finished query, once.</summary>
        public bool TryTakeResult(out UHPAVaultResult value)
        {
            value = result;
            if (!hasResult) return false;
            hasResult = false;
            return true;
        }

        private void Finish(in UHPABodyData body, in UHPAGaitSettings settings)
        {
            result = UHPAVaultQuery.Evaluate(body, settings, input, faceHits, topHits);
            hasResult = true;
            stage = 0;
        }

        private static SupportProbeRequest Request(in UHPAMantleRay ray)
            => new SupportProbeRequest(ray.Origin, ray.Origin, Quaternion.identity, Vector3.zero, -(Vector3)ray.Direction,
                0f, ray.Length, 0f, ray.Length * 1.01f + 1e-3f, 90f);

        private static UHPAMantleHit Hit(UHPASurfaceQueryBatch batch, int slot)
        {
            var probe = batch.GetResult(slot);
            if (probe.Failure == SupportProbeFailure.OriginObstructed) return new UHPAMantleHit { Blocked = 1 };
            if (!probe.Succeeded) return default;
            return new UHPAMantleHit { Point = probe.Hit.Point, Normal = probe.Hit.Normal, Valid = 1 };
        }
    }
}
