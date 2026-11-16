using System.Collections.Generic;
using Unity.Collections;
using UHPA.Baked;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Gait
{
    /// <summary>
    /// Host-side terrain perception for one body (spec docs/uhpa/specs/terrain-phase-b.md §1/§2), so any
    /// hero gets slopes and stairs by calling it around its gait step. Per frame, for each foot: the planted
    /// contact or landing target; for a swinging foot also 8 surface samples under its swing chord and the
    /// heel, toe and both sole edges of its landing pose. All probes go into the host's single shared
    /// <see cref="UHPASurfaceQueryBatch"/> (no per-body physics reads).
    /// <para>Frame order for N bodies: batch.Clear → Collect(each body) → batch.Schedule/Complete →
    /// Fill(each body's UHPAGaitInput) → step each gait.</para>
    /// Planned from the previous update's gait state, which is what the gait expects. Assumes world Y up.
    /// </summary>
    public sealed class UHPATerrainProbes
    {
        private readonly int[] footSlots = new int[2];
        private readonly int[] obstacleSlots = new int[2 * UHPAObstaclePerception.Samples];
        private const int ObstacleTailSamples = 2;
        private readonly int[] obstacleTailSlots = new int[2 * ObstacleTailSamples];
        private readonly float3[] obstacleStarts = new float3[2];
        private readonly float[] obstacleSpacings = new float[2];
        private readonly float[] obstacleLandingRuns = new float[2];
        private readonly float[] obstacleHalfWidths = new float[2];
        private readonly float[] obstacleHalfLengths = new float[2];
        private readonly UHPAObstacleSpan[] obstacleRefinements = new UHPAObstacleSpan[2];
        private float3 obstacleDirection;
        private float obstacleTolerance, obstacleStepLimit, obstacleSurfaceDeviation;
        private int obstacleFaceSlot = -1;
        private readonly int[] soleSlots = new int[8];
        private readonly int[] profileSlots = new int[2 * UHPASwingProfile.Samples];
        private readonly int[] profileSides = new int[4 * UHPASwingProfile.Samples];
        private readonly float3[] profileStarts = new float3[2], profileEnds = new float3[2];
        // Crawl supports, per side: palm, knee, knee front, then the shin samples.
        private const int CrawlSlotsPerSide = 3 + CrawlContact.ShinSamples;
        private readonly int[] crawlSlots = new int[2 * CrawlSlotsPerSide];
        // Crawl: ground ahead of the leading support along the travel (UHPACrawlState.AheadPoint).
        private int aheadSlot = -1;
        private readonly IReadOnlyList<Collider> selfColliders;
        private int owner;
        private bool collected;
        private readonly UHPATerrainFootholdProbes footholds = new UHPATerrainFootholdProbes();

        /// <param name="selfColliders">The body's own colliders, ignored by its probes (may be null).</param>
        public UHPATerrainProbes(IReadOnlyList<Collider> selfColliders = null) => this.selfColliders = selfColliders;

        /// <summary>
        /// Queue this body's probes. hips: world position of the hips (probe joint root); rootPosition and
        /// rootRotation: the gait root; height: body height in metres (probe range).
        /// </summary>
        public void Collect(UHPASurfaceQueryBatch batch, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, Vector3 hips, Vector3 rootPosition, Quaternion rootRotation, float height)
            => Collect(batch, state, body, settings, hips, rootPosition, rootRotation, height, default(UHPAMantlePlan), false);

        /// <summary>Same, for a host that holds the mantle plan outside the state (the gait source's MantlePlan).
        /// The jump-flight preview replays the previous input, and a mantle command in it needs its plan.</summary>
        public void Collect(UHPASurfaceQueryBatch batch, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, Vector3 hips, Vector3 rootPosition, Quaternion rootRotation, float height,
            in UHPAMantlePlan mantlePlan)
            => Collect(batch, state, body, settings, hips, rootPosition, rootRotation, height, mantlePlan, true);

        private void Collect(UHPASurfaceQueryBatch batch, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, Vector3 hips, Vector3 rootPosition, Quaternion rootRotation, float height,
            in UHPAMantlePlan mantlePlan, bool explicitPlan)
        {
            if (owner == 0) owner = batch.RegisterOwner(selfColliders);
            bool jumpFlight = state.Jump.Phase == UHPAJumpPhase.Air
                || state.Previous.HasGroundedSample != 0 && state.Previous.Grounded == 0;
            var flightPose = state.LastOutput;
            if (jumpFlight && state.Previous.DeltaTime > 0f)
            {
                // The released foot can move opposite to the root (a leading foot gathers back
                // under the hips). Translating last frame's sole probes with the root missed the
                // ledge under its retreating heel. Preview the pure gait on a copy using the host's
                // current transform, then query those feet; the real state still advances only once.
                var preview = state;
                var next = state.PreviousInput;
                next.RootPosition = rootPosition;
                next.RootRotation = rootRotation;
                next.ActualVelocity = ((float3)rootPosition - state.PreviousRootPosition) / next.DeltaTime;
                next.VerticalVelocity = math.dot(next.ActualVelocity, math.mul(next.RootRotation, new float3(0, 1, 0)));
                next.JumpRequested = 0;
                // The preview replays the previous mantle command (its plan is held outside the state) on its own
                // copy of the hold, so it neither needs nor disturbs the real one.
                var hold = explicitPlan ? mantlePlan : default(UHPAMantlePlan);
                if (next.Mantle.Plan.Valid != 0) next.Mantle.Plan = hold;
                GaitCycle.Step(ref preview, body, settings, next, ref hold, out flightPose, false);
            }
            float3 rootDelta = (float3)rootPosition - state.PreviousRootPosition;
            float3 travel = state.Initialized != 0 && state.Previous.DeltaTime > 0f
                ? rootDelta / state.Previous.DeltaTime : state.Previous.ActualVelocity;
            travel.y = 0f;
            float idleSpeed = settings.IdleSpeedFraction * math.sqrt(settings.Gravity * body.MinimumLegReach);
            if (math.lengthsq(travel) < idleSpeed * idleSpeed) travel = float3.zero;
            float3 facing = rootRotation * Vector3.forward;
            facing.y = 0f;
            obstacleDirection = math.normalizesafe(travel, math.normalizesafe(facing, new float3(0, 0, 1)));
            // A run must see floor beyond its next stride before either target freezes.
            float lookahead = math.max(settings.ObstacleLookaheadFraction * body.MinimumLegReach,
                state.Stride + settings.FootLengthHeightFraction * body.Height);
            // Predict a complete support exchange while host velocity and gait respond to a run.
            // The existing batched samples cover this horizon; no additional casts are scheduled.
            float responseHorizon = 1f / settings.WalkFrequencyMin + settings.GaitResponseSeconds + settings.SpeedResponseSeconds;
            if (state.Mode == UHPAGaitMode.Run) lookahead = math.max(lookahead, math.length(travel) * responseHorizon);
            obstacleTolerance = .005f * body.MinimumLegReach;
            obstacleSurfaceDeviation = TerrainFoothold.SoleClearanceFraction * body.MinimumLegReach;
            obstacleStepLimit = settings.StepOverFraction * body.MinimumLegReach;
            bool obstacleScan = !jumpFlight && state.Previous.CrawlRequested == 0
                && state.Previous.Mantle.Active == 0 && state.Previous.Vault.Armed == 0;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var limb = left ? body.LeftLeg : body.RightLeg;
                var foot = left ? state.LeftFoot : state.RightFoot;
                obstacleLandingRuns[side] = GaitCycle.ObstacleLandingRun(limb, body, settings, rootRotation, obstacleDirection);
                obstacleHalfWidths[side] = GaitCycle.ObstacleSoleHalfWidth(limb, body, settings, rootRotation, obstacleDirection);
                obstacleHalfLengths[side] = GaitCycle.ObstacleSoleHalfLength(limb, body, settings, rootRotation, obstacleDirection);
                var airborneFoot = left ? flightPose.LeftFoot : flightPose.RightFoot;
                Vector3 point = state.Initialized == 0
                    ? rootPosition + rootRotation * (Vector3)limb.ContactReference
                    : jumpFlight ? (Vector3)airborneFoot.ContactPosition
                    : (Vector3)(foot.Planted != 0 ? foot.ContactPosition : foot.LandingTarget);
                footSlots[side] = batch.Add(owner, Probe(hips, point, rootRotation, height));
                obstacleStarts[side] = state.Initialized == 0 ? (float3)point
                    : foot.Planted != 0 ? foot.ContactPosition : foot.LiftoffPoint;
                // The root's face ray can see farther than a trailing foot's original scan.
                // Preserve that foot's takeoff coverage while reaching the same forward horizon.
                float behindRoot = math.max(0f,
                    math.dot((float3)rootPosition - obstacleStarts[side], obstacleDirection));
                obstacleSpacings[side] = (lookahead + behindRoot) / UHPAObstaclePerception.Samples;
                var obstacle = foot.Obstacle;
                if (obstacle.EdgeResolution > 0f)
                    obstacle.EdgeResolution = math.max(obstacle.EdgeResolution, obstacleTolerance);
                obstacleRefinements[side] = obstacle.Valid != 0 && obstacle.EdgeResolution > 0f
                    && math.dot(math.normalizesafe((obstacle.Far - obstacle.Near) * new float3(1, 0, 1)), obstacleDirection) > 1f - 1e-4f
                    ? obstacle : default;
                for (int k = 0; k < UHPAObstaclePerception.Samples; k++)
                {
                    float3 ahead = obstacleStarts[side] + obstacleDirection * ((k + 1) * obstacleSpacings[side]);
                    if (obstacleRefinements[side].Valid != 0)
                    {
                        int half = UHPAObstaclePerception.Samples / 2;
                        float t = (k % half) / (half - 1f);
                        ahead = k < half ? obstacle.Near + obstacleDirection * (t * obstacle.EdgeResolution)
                            : obstacle.Far - obstacleDirection * ((1f - t) * obstacle.EdgeResolution);
                    }
                    obstacleSlots[side * UHPAObstaclePerception.Samples + k] = obstacleScan
                        ? batch.Add(owner, new SupportProbeRequest(hips, ahead, rootRotation, Vector3.zero,
                            Vector3.up, height, height * 2f, 0f, height * 4f, 90f)) : -1;
                }
                // Keep the foundation's approach sample positions and edge resolution unchanged.
                // Two tail probes prove the reserved landing without moving the detection horizon.
                for (int k = 0; k < ObstacleTailSamples; k++)
                {
                    float distance = lookahead + behindRoot
                        + obstacleLandingRuns[side] * (k + 1f) / ObstacleTailSamples
                        + (k == ObstacleTailSamples - 1 ? obstacleSpacings[side] : 0f);
                    float3 ahead = obstacleStarts[side] + obstacleDirection * distance;
                    obstacleTailSlots[side * ObstacleTailSamples + k] = obstacleScan && obstacleRefinements[side].Valid == 0
                        ? batch.Add(owner, new SupportProbeRequest(hips, ahead, rootRotation, Vector3.zero,
                            Vector3.up, height, height * 2f, 0f, height * 4f, 90f)) : -1;
                }
                // Frozen gait chords span the old ledge. On touchdown those heights would be read
                // against the newly landed feet and invent a short stair, multiplying cadence.
                bool swinging = !jumpFlight && state.Initialized != 0 && foot.Planted == 0;
                profileStarts[side] = foot.LiftoffPoint;
                profileEnds[side] = foot.LandingTarget;
                for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    profileSlots[side * UHPASwingProfile.Samples + k] = swinging
                        ? batch.Add(owner, Probe(hips, Vector3.Lerp(foot.LiftoffPoint, foot.LandingTarget,
                            UHPASwingProfile.Parameter(k)), rootRotation, height)) : -1;
                float3 lateral = math.mul((quaternion)rootRotation, new float3(1, 0, 0));
                float width = math.max(math.abs(FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, 2).x),
                    math.abs(FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, 3).x));
                for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    for (int edge = 0; edge < 2; edge++)
                        profileSides[(side * UHPASwingProfile.Samples + k) * 2 + edge] = swinging && settings.FootholdSupportFraction > 0f
                            ? batch.Add(owner, Probe(hips, (Vector3)(math.lerp(foot.LiftoffPoint, foot.LandingTarget,
                                UHPASwingProfile.Parameter(k)) + lateral * width * (edge == 0 ? -1f : 1f)), rootRotation, height)) : -1;
                if (jumpFlight)
                {
                    // Gait anchors stay at takeoff while flight owns the feet. Probing those anchors
                    // kept lifting a departed foot onto the old ledge, even after a whole-leg drop.
                    quaternion sole = math.mul(airborneFoot.Rotation, math.inverse(limb.EndRotationInRoot));
                    for (int k = 0; k < 4; k++)
                        soleSlots[side * 4 + k] = batch.Add(owner, Probe(hips,
                            airborneFoot.Position + math.mul(sole,
                                FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, k)), rootRotation, height));
                }
                else if (swinging)
                {
                    GaitCycle.LandingSolePoints(foot, limb, body, settings, out var heel, out var toe, out var inner, out var outer);
                    soleSlots[side * 4] = batch.Add(owner, Probe(hips, heel, rootRotation, height));
                    soleSlots[side * 4 + 1] = batch.Add(owner, Probe(hips, toe, rootRotation, height));
                    soleSlots[side * 4 + 2] = batch.Add(owner, Probe(hips, inner, rootRotation, height));
                    soleSlots[side * 4 + 3] = batch.Add(owner, Probe(hips, outer, rootRotation, height));
                }
                else for (int k = 0; k < 4; k++) soleSlots[side * 4 + k] = -1;
            }
            footholds.Collect(batch, owner, state, body, settings, hips, rootPosition, rootRotation, height, jumpFlight, footSlots, soleSlots);
            // Crawl (once its supports exist): each palm and knee at its planted contact or landing target,
            // the stretch just ahead of each knee and the surface under each shin.
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                int slot = side * CrawlSlotsPerSide;
                if (state.Crawl.Initialized == 0)
                {
                    for (int k = 0; k < CrawlSlotsPerSide; k++) crawlSlots[slot + k] = -1;
                    continue;
                }
                var leg = left ? body.LeftLeg : body.RightLeg;
                var palm = left ? state.Crawl.LeftPalm : state.Crawl.RightPalm;
                var knee = left ? state.Crawl.LeftKnee : state.Crawl.RightKnee;
                Vector3 kneePoint = (Vector3)Target(knee);
                crawlSlots[slot] = batch.Add(owner, Probe(hips, (Vector3)Target(palm), rootRotation, height));
                crawlSlots[slot + 1] = batch.Add(owner, Probe(hips, kneePoint, rootRotation, height));
                crawlSlots[slot + 2] = batch.Add(owner, Probe(hips,
                    (Vector3)CrawlContact.KneeFrontPoint(kneePoint, rootRotation, leg), rootRotation, height));
                for (int k = 0; k < CrawlContact.ShinSamples; k++)
                    crawlSlots[slot + 3 + k] = batch.Add(owner, Probe(hips,
                        (Vector3)CrawlContact.ShinSamplePoint(kneePoint, rootRotation, leg, k), rootRotation, height));
            }
            aheadSlot = state.Crawl.Initialized != 0
                ? batch.Add(owner, Probe(hips, (Vector3)state.Crawl.AheadPoint, rootRotation, height)) : -1;
            float3 groundNormal = math.normalizesafe(state.Previous.GroundNormal, new float3(0, 1, 0));
            float3 ground = state.Initialized != 0 ? state.Previous.GroundPoint : (float3)rootPosition;
            ground.x = rootPosition.x;
            ground.z = rootPosition.z;
            if (state.Initialized != 0)
                ground.y = UHPAObstaclePerception.PlaneHeight(ground, state.Previous.GroundPoint, groundNormal);
            float3 faceStart = ground + new float3(0, (settings.StepOverFraction + .002f)
                * body.MinimumLegReach, 0);
            // Follow the support plane so a continuous uphill slope cannot look like a high wall.
            float3 faceDirection = obstacleDirection;
            faceDirection.y = -math.dot(obstacleDirection.xz, groundNormal.xz) / math.max(groundNormal.y, 1e-3f);
            faceDirection = math.normalizesafe(faceDirection, obstacleDirection);
            obstacleFaceSlot = obstacleScan ? batch.Add(owner, new SupportProbeRequest(hips,
                faceStart, rootRotation, Vector3.zero, -faceDirection, 0f, lookahead,
                0f, height * 4f, 45f)) : -1;
            collected = true;
        }

        private static float3 Target(in UHPAFootGaitState support) => support.Planted != 0 ? support.ContactPosition : support.LandingTarget;

        /// <summary>Write the completed probe results into the gait input (after batch.Complete).</summary>
        public void Fill(UHPASurfaceQueryBatch batch, ref UHPAGaitInput input)
        {
            if (!collected) return;
            input.HasTerrainProbeSample = 1;
            var leftObstacleSamples = ObstacleSamples(batch, 0);
            var rightObstacleSamples = ObstacleSamples(batch, 1);
            input.LeftObstacle = Obstacle(leftObstacleSamples, 0, input.GroundPoint, input.GroundNormal);
            input.RightObstacle = Obstacle(rightObstacleSamples, 1, input.GroundPoint, input.GroundNormal);
            input.TerrainObstacleHit = Hit(batch, obstacleFaceSlot);
            if (input.TerrainObstacleHit.Valid != 0
                && UHPAObstaclePerception.FaceContinuesPassableRise(leftObstacleSamples, obstacleStarts[0],
                    obstacleDirection, input.TerrainObstacleHit, input.GroundPoint, input.GroundNormal,
                    obstacleStepLimit, obstacleTolerance)
                && UHPAObstaclePerception.FaceContinuesPassableRise(rightObstacleSamples, obstacleStarts[1],
                    obstacleDirection, input.TerrainObstacleHit, input.GroundPoint, input.GroundNormal,
                    obstacleStepLimit, obstacleTolerance))
                input.TerrainObstacleHit = default;
            input.LeftGroundHit = Hit(batch, footSlots[0]);
            input.RightGroundHit = Hit(batch, footSlots[1]);
            input.LeftHeelHit = Hit(batch, soleSlots[0]);
            input.LeftToeHit = Hit(batch, soleSlots[1]);
            input.LeftInnerHit = Hit(batch, soleSlots[2]);
            input.LeftOuterHit = Hit(batch, soleSlots[3]);
            input.RightHeelHit = Hit(batch, soleSlots[4]);
            input.RightToeHit = Hit(batch, soleSlots[5]);
            input.RightInnerHit = Hit(batch, soleSlots[6]);
            input.RightOuterHit = Hit(batch, soleSlots[7]);
            input.LeftSwingProfile = Profile(batch, 0);
            input.RightSwingProfile = Profile(batch, UHPASwingProfile.Samples);
            footholds.Fill(batch, ref input);
            input.LeftPalmGroundHit = Hit(batch, crawlSlots[0]);
            input.LeftKneeGroundHit = Hit(batch, crawlSlots[1]);
            input.LeftKneeFrontHit = Hit(batch, crawlSlots[2]);
            input.LeftShinProfile = Shin(batch, 3);
            input.RightPalmGroundHit = Hit(batch, crawlSlots[CrawlSlotsPerSide]);
            input.RightKneeGroundHit = Hit(batch, crawlSlots[CrawlSlotsPerSide + 1]);
            input.RightKneeFrontHit = Hit(batch, crawlSlots[CrawlSlotsPerSide + 2]);
            input.RightShinProfile = Shin(batch, CrawlSlotsPerSide + 3);
            input.CrawlAheadHit = Hit(batch, aheadSlot);
        }

        private FixedList512Bytes<UHPAGroundHit> ObstacleSamples(UHPASurfaceQueryBatch batch, int side)
        {
            var samples = new FixedList512Bytes<UHPAGroundHit>();
            int offset = side * UHPAObstaclePerception.Samples;
            if (obstacleSlots[offset] < 0) return samples;
            for (int k = 0; k < UHPAObstaclePerception.Samples; k++)
                samples.Add(Hit(batch, obstacleSlots[offset + k]));
            if (obstacleRefinements[side].Valid == 0)
                for (int k = 0; k < ObstacleTailSamples; k++)
                    samples.Add(Hit(batch, obstacleTailSlots[side * ObstacleTailSamples + k]));
            return samples;
        }

        private UHPAObstacleSpan Obstacle(in FixedList512Bytes<UHPAGroundHit> samples, int side,
            float3 ground, float3 normal)
        {
            if (obstacleRefinements[side].Valid != 0)
                return UHPAObstaclePerception.RefineSpan(samples, obstacleRefinements[side], ground,
                    math.normalizesafe(normal, new float3(0, 1, 0)), obstacleTolerance, obstacleHalfWidths[side]);
            UHPAObstaclePerception.TryFindSpan(samples, obstacleStarts[side], obstacleDirection,
                obstacleSpacings[side], ground, math.normalizesafe(normal, new float3(0, 1, 0)), obstacleTolerance, out var span, obstacleLandingRuns[side], obstacleHalfWidths[side], obstacleSurfaceDeviation, obstacleHalfLengths[side]);
            return span;
        }

        private UHPAShinProfile Shin(UHPASurfaceQueryBatch batch, int offset)
        {
            var a = Hit(batch, crawlSlots[offset]);
            var b = Hit(batch, crawlSlots[offset + 1]);
            var c = Hit(batch, crawlSlots[offset + 2]);
            if (a.Valid == 0 || b.Valid == 0 || c.Valid == 0) return default;
            return new UHPAShinProfile { PointA = a.Point, PointB = b.Point, PointC = c.Point, Valid = 1 };
        }

        /// <summary>Probes per body and frame at most (sizing for the shared batch).</summary>
        public const int MaximumProbes = 2 * (1 + UHPASwingProfile.Samples + 4 + UHPAObstaclePerception.Samples) + 2 * CrawlSlotsPerSide + 2
            + UHPATerrainFootholdProbes.MaximumProbes + 4 * UHPASwingProfile.Samples + 2 * ObstacleTailSamples;

        // A vertical line from one body height above to two below the candidate (stairs down), any surface
        // up to 60 deg (slopes to 30 deg plus margin), joint envelope generous: placement is the gait's job.
        private static SupportProbeRequest Probe(Vector3 hips, Vector3 candidate, Quaternion rotation, float height)
            => new SupportProbeRequest(hips, candidate, rotation, Vector3.zero, Vector3.up,
                height, height * 2, 0, height * 4, 60);

        private static UHPAGroundHit Hit(UHPASurfaceQueryBatch batch, int slot)
        {
            if (slot < 0) return default;
            var result = batch.GetResult(slot);
            return result.Succeeded ? new UHPAGroundHit { Point = result.Hit.Point, Normal = result.Hit.Normal, Valid = 1 } : default;
        }

        private UHPASwingProfile Profile(UHPASurfaceQueryBatch batch, int offset)
        {
            if (profileSlots[offset] < 0) return default;
            int side = offset / UHPASwingProfile.Samples;
            var profile = new UHPASwingProfile { Valid = 1, HasSampleChord = 1, HasCentreHeights = 1,
                SampleStart = profileStarts[side], SampleEnd = profileEnds[side] };
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                var hit = Hit(batch, profileSlots[offset + k]);
                if (hit.Valid == 0) return default;
                if (k < 4) profile.CentreHeightsA[k] = hit.Point.y; else profile.CentreHeightsB[k - 4] = hit.Point.y;
                float height = hit.Point.y;
                for (int edge = 0; edge < 2; edge++)
                {
                    var across = Hit(batch, profileSides[(side * UHPASwingProfile.Samples + k) * 2 + edge]);
                    if (across.Valid == 0) continue;
                    float predicted = hit.Point.y - math.dot(hit.Normal.xz, across.Point.xz - hit.Point.xz) / math.max(hit.Normal.y, 1e-4f);
                    // A continuous cross-slope already has an exact support plane. Only a distinct
                    // raised object beside the chord needs a wider swing envelope.
                    if (across.Point.y > predicted + 1e-4f) height = math.max(height, across.Point.y);
                }
                if (k < 4) profile.HeightsA[k] = height; else profile.HeightsB[k - 4] = height;
            }
            return profile;
        }
    }
}
