using UHPA.Baked;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Gait
{
    /// <summary>Fixed storage, one shared batch. Alternative footprints are measured before changing a target.</summary>
    internal sealed class UHPATerrainFootholdProbes
    {
        public const int MaximumProbes = 2 * (TerrainFoothold.Candidates - 1) * TerrainFoothold.SamplesPerCandidate;
        private readonly int[] slots = new int[2 * TerrainFoothold.Candidates * TerrainFoothold.SamplesPerCandidate];
        private readonly float3[] targets = new float3[2];
        private readonly float3[] lifts = new float3[2];
        private readonly bool[] active = new bool[2];
        private readonly bool[] searchAlternatives = new bool[2];
        private UHPAGaitSettings settings;
        private float leg;
        private UHPABodyData bodyData;
        private UHPAGaitState gaitState;
        private readonly float3[] landingRoots = new float3[2];

        public void Collect(UHPASurfaceQueryBatch batch, int owner, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, Vector3 hips, Vector3 root, Quaternion rotation,
            float height, bool flight, int[] centreSlots, int[] footprintSlots)
        {
            settings = s; leg = body.MinimumLegReach;
            bodyData = body; gaitState = state;
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                var limb = side == 0 ? body.LeftLeg : body.RightLeg;
                var lastGround = side == 0 ? state.PreviousInput.LeftGroundHit : state.PreviousInput.RightGroundHit;
                bool stairRamp = state.PreviousInput.GroundNormal.y < .9999f && lastGround.Valid != 0
                    && lastGround.Normal.y > .9999f
                    && math.abs(lastGround.Point.y - foot.LastPlantPosition.y) > s.FootLiftFraction * leg;
                var priorProfile = side == 0 ? state.PreviousInput.LeftSwingProfile : state.PreviousInput.RightSwingProfile;
                stairRamp |= TerrainFoothold.IsStairProfile(priorProfile, foot.LiftoffPoint.y,
                    lastGround.Valid != 0 ? lastGround.Point.y : foot.LandingTarget.y, leg, s);
                // Existing tread placement owns recognized flights. Jumps, crawls and traversal own their contacts.
                active[side] = s.FootholdSupportFraction > 0f && !flight && foot.Obstacle.Valid == 0 && !stairRamp && state.Initialized != 0 && foot.Planted == 0
                    && (state.StairTread <= 0f || TerrainFoothold.MixedHeights(side == 0 ? state.PreviousInput.LeftSwingProfile : state.PreviousInput.RightSwingProfile,
                        foot.LiftoffPoint.y, foot.LandingTarget.y, .005f * leg)) && state.Crawl.Blend <= 0f && state.LastOutput.Mantle.Blend <= 0f && state.LastOutput.Vault.Blend <= 0f;
                targets[side] = foot.LandingTarget; lifts[side] = foot.LiftoffPoint;
                float speed = math.length(state.SmoothedVelocity);
                float remaining = (1f - foot.SwingProgress) * (1f - state.DutyFactor) * state.Stride / math.max(speed, .01f);
                landingRoots[side] = (float3)root + state.SmoothedVelocity * remaining;
                var prior = side == 0 ? state.PreviousInput.LeftFoothold : state.PreviousInput.RightFoothold;
                searchAlternatives[side] = foot.TerrainRejected != 0 || prior.HasSample != 0 && prior.Supported == 0;
                if (!active[side]) continue;
                slots[Index(side, 0, 0)] = centreSlots[side];
                for (int k = 0; k < 4; k++) slots[Index(side, 0, k + 1)] = footprintSlots[side * 4 + k];
                // A valid original footprint needs no alternate casts. A newly invalid footprint
                // is held for this frame; the next batch searches alternatives before any commitment.
                if (!searchAlternatives[side]) continue;
                float3 forward = math.normalizesafe(state.SmoothedVelocity * new float3(1, 0, 1), math.mul((quaternion)rotation, new float3(0, 0, 1)));
                float3 right = math.normalizesafe(math.cross(new float3(0, 1, 0), forward));
                GaitCycle.LandingSolePoints(foot, limb, body, s, out var heel, out var toe, out var inner, out var outer);
                float maxStep = (state.Mode == UHPAGaitMode.Run ? s.RunStrideMaxFraction : s.WalkStrideMaxFraction) * leg;
                for (int c = 1; c < TerrainFoothold.Candidates; c++)
                {
                    float3 point = TerrainFoothold.Candidate(c, foot.LandingTarget, foot.LiftoffPoint,
                        forward, right, state.Stride, GaitMath.HipWidth(body), maxStep, s);
                    for (int k = 0; k < TerrainFoothold.SamplesPerCandidate; k++)
                    {
                        float3 offset = k == 0 ? 0f : (k == 1 ? heel : k == 2 ? toe : k == 3 ? inner : outer) - foot.LandingTarget;
                        slots[Index(side, c, k)] = batch.Add(owner, new SupportProbeRequest(hips, point + offset,
                            rotation, Vector3.zero, Vector3.up, height, height * 2f, 0f, height * 4f, 60f));
                    }
                }
            }
        }

        public void Fill(UHPASurfaceQueryBatch batch, ref UHPAGaitInput input)
        {
            input.LeftFoothold = Read(batch, 0, input);
            input.RightFoothold = Read(batch, 1, input);
        }

        private UHPATerrainFoothold Read(UHPASurfaceQueryBatch batch, int side, in UHPAGaitInput current)
        {
            if (!active[side]) return default;
            var foot = side == 0 ? gaitState.LeftFoot : gaitState.RightFoot;
            // A long stride can lose more than a step-over height on a continuous slope. Its fresh
            // centre chord and entire sole must prove that surface before the discrete-drop gate.
            if (GaitCycle.IsContinuousSlopeSupport(foot, side == 0, bodyData, current)
                || GaitCycle.IsBeyondRoughSoleRise(foot, side == 0, bodyData, settings, current)) return default;
            var result = new UHPATerrainFoothold { HasSample = 1, SampleTarget = targets[side], ClearanceHeight = lifts[side].y };
            for (int k = 0; k < TerrainFoothold.SamplesPerCandidate; k++)
            {
                var sample = Hit(batch, side, 0, k);
                if (sample.Valid != 0 && !GaitCycle.StepExceedsHeightLimit(sample.Point.y, lifts[side].y, leg, settings))
                    result.ClearanceHeight = math.max(result.ClearanceHeight, sample.Point.y);
            }
            var measuredProfile = side == 0 ? current.LeftSwingProfile : current.RightSwingProfile;
            if (measuredProfile.Valid != 0)
                for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    if (!GaitCycle.StepExceedsHeightLimit(measuredProfile.Height(k), lifts[side].y, leg, settings))
                        result.ClearanceHeight = math.max(result.ClearanceHeight, measuredProfile.Height(k));
            var original = Hit(batch, side, 0, 0);
            // A raised ordinary stair is still owned by the established stair solver while its grid forms.
            // Rough-ground stones stop at .2 L; taller rises belong to the existing flight planner.
            float rise = original.Point.y - lifts[side].y;
            if (original.Valid != 0 && (rise > settings.RoughGroundHeightFraction * leg
                || rise < -settings.RoughGroundHeightFraction * leg
                    && TerrainFoothold.WithinStepHeight(original.Point.y, lifts[side].y, leg, settings))) return default;
            int candidateCount = searchAlternatives[side] ? TerrainFoothold.Candidates : 1;
            for (int c = 0; c < candidateCount; c++)
            {
                var centre = Hit(batch, side, c, 0);
                if (centre.Valid == 0 || !TerrainFoothold.WithinStepHeight(centre.Point.y, lifts[side].y, leg, settings)) continue;
                var rawCentre = centre;
                centre = TerrainFoothold.FitPlane(centre, Hit(batch, side, c, 1), Hit(batch, side, c, 2),
                    Hit(batch, side, c, 3), Hit(batch, side, c, 4), leg, settings);
                if (!TerrainFoothold.Accept(centre, Hit(batch, side, c, 1), Hit(batch, side, c, 2),
                        Hit(batch, side, c, 3), Hit(batch, side, c, 4), leg, settings)) continue;
                if (c != 0 && !GaitCycle.CanReachFoothold(centre.Point, centre.Normal, side == 0,
                    landingRoots[side], gaitState, bodyData, settings, current)) continue;
                result.Point = centre.Point; result.Normal = centre.Normal;
                result.Supported = 1;
                var profile = side == 0 ? current.LeftSwingProfile : current.RightSwingProfile;
                bool rough = TerrainFoothold.MixedHeights(profile, lifts[side].y, rawCentre.Point.y, .005f * leg)
                    || math.length(centre.Normal - current.GroundNormal) > settings.MicroTerrainFraction;
                result.Adjusted = (byte)(c != 0 || rough || math.any(centre.Point != rawCentre.Point) ? 1 : 0);
                // Returning to liftoff is the stopping step, never permission to advance the root.
                result.Blocked = (byte)(c == TerrainFoothold.Candidates - 1 ? 1 : 0);
                return result;
            }
            result.Blocked = (byte)(searchAlternatives[side] ? 1 : 0);
            return result;
        }

        private static int Index(int side, int candidate, int sample)
            => (side * TerrainFoothold.Candidates + candidate) * TerrainFoothold.SamplesPerCandidate + sample;

        private UHPAGroundHit Hit(UHPASurfaceQueryBatch batch, int side, int candidate, int sample)
        {
            var hit = batch.GetResult(slots[Index(side, candidate, sample)]);
            return hit.Succeeded ? new UHPAGroundHit { Point = hit.Hit.Point, Normal = hit.Hit.Normal, Valid = 1 } : default;
        }
    }
}
