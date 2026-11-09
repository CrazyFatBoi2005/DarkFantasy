using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        internal static float ObstacleLandingRun(in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings settings, quaternion frame, float3 direction)
        {
            ObstacleSoleExtents(limb, body, settings, frame, direction, out float leading, out float trailing);
            return leading + trailing + 2f * settings.ObstacleClearanceFraction * body.MinimumLegReach;
        }

        internal static float ObstacleSoleHalfWidth(in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings settings, quaternion frame, float3 direction)
        {
            float3 side = math.cross(new float3(0, 1, 0), direction);
            ObstacleSoleExtents(limb, body, settings, frame, side, out float leading, out float trailing);
            return math.max(leading, trailing);
        }

        internal static float ObstacleSoleHalfLength(in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings settings, quaternion frame, float3 direction)
        {
            ObstacleSoleExtents(limb, body, settings, frame, direction, out float leading, out float trailing);
            return math.max(leading, trailing);
        }

        private static void ClearStairFlight(ref UHPAGaitState state)
        {
            state.StairTread = state.StairTreadMin = state.StairTreadMax = 0f;
            state.StairRise = state.StairSeconds = state.StairCycleAge = 0f;
            state.StairEdgeValid = state.StairLastRiserValid = state.StairFlightEntered = 0;
            state.StairFlightStartHeight = 0f;
        }

        /// <summary>Proves a continuous tilted plane or connected crease from this frame's chord and
        /// entire footprint. Rough rocks and disconnected lower platforms remain foothold problems.</summary>
        public static bool IsContinuousSlopeSupport(in UHPAFootGaitState foot, bool left,
            in UHPABodyData body, in UHPAGaitInput input)
        {
            var hit = left ? input.LeftGroundHit : input.RightGroundHit;
            var profile = left ? input.LeftSwingProfile : input.RightSwingProfile;
            float tolerance = .005f * body.MinimumLegReach;
            if (hit.Valid == 0 || !math.all(math.isfinite(hit.Point)) || !math.all(math.isfinite(hit.Normal))
                || foot.LiftoffNormal.y >= .9999f && hit.Normal.y >= .9999f) return false;
            if (!ConnectedSupportPlanes(foot, hit, profile, tolerance))
                return GroundedSinglePlaneSupport(foot, left, body, input, hit, profile, tolerance);
            float endOnStart = SupportPlaneHeight(foot.LiftoffPoint, foot.LiftoffNormal, hit.Point);
            float startOnEnd = SupportPlaneHeight(hit.Point, hit.Normal, foot.LiftoffPoint);
            bool lower = foot.LiftoffPoint.y <= startOnEnd + tolerance && hit.Point.y <= endOnStart + tolerance;
            float normalTolerance = tolerance / math.max(body.MinimumLegReach, 1e-4f);
            for (int k = 0; k < 4; k++)
            {
                var sample = k == 0 ? (left ? input.LeftHeelHit : input.RightHeelHit)
                    : k == 1 ? (left ? input.LeftToeHit : input.RightToeHit)
                    : k == 2 ? (left ? input.LeftInnerHit : input.RightInnerHit)
                    : (left ? input.LeftOuterHit : input.RightOuterHit);
                if (sample.Valid == 0 || math.min(math.length(sample.Normal - foot.LiftoffNormal),
                    math.length(sample.Normal - hit.Normal)) > normalTolerance) return false;
                float a = SupportPlaneHeight(foot.LiftoffPoint, foot.LiftoffNormal, sample.Point);
                float b = SupportPlaneHeight(hit.Point, hit.Normal, sample.Point);
                if (math.abs(sample.Point.y - (lower ? math.min(a, b) : math.max(a, b))) > tolerance) return false;
            }
            return true;
        }

        // Logical liftoff may include a sole-clearance offset. The grounded host and this frame's
        // complete physical chord can independently prove that it is still the same tilted plane.
        private static bool GroundedSinglePlaneSupport(in UHPAFootGaitState foot, bool left,
            in UHPABodyData body, in UHPAGaitInput input, in UHPAGroundHit hit,
            in UHPASwingProfile profile, float tolerance)
        {
            float normalTolerance = tolerance / math.max(body.MinimumLegReach, 1e-4f);
            if (!math.all(math.isfinite(input.GroundPoint)) || !math.all(math.isfinite(input.GroundNormal))
                || input.HasGroundedSample == 0 || input.Grounded == 0 || profile.Valid == 0
                || profile.HasSampleChord == 0 || hit.Normal.y >= .9999f || hit.Normal.y <= 1e-3f
                || math.length(input.GroundNormal - hit.Normal) > normalTolerance
                || math.abs(input.GroundPoint.y - SupportPlaneHeight(hit.Point, hit.Normal, input.GroundPoint)) > tolerance
                || math.distance(profile.SampleStart.xz, foot.LiftoffPoint.xz) > tolerance
                || math.distance(profile.SampleEnd.xz, hit.Point.xz) > tolerance
                || math.distance(profile.SampleEnd.xz, foot.LandingTarget.xz) > tolerance) return false;
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float3 point = math.lerp(profile.SampleStart, profile.SampleEnd, UHPASwingProfile.Parameter(k));
                if (!math.all(math.isfinite(point)) || !math.isfinite(profile.PerceptionHeight(k))
                    || math.abs(profile.PerceptionHeight(k) - SupportPlaneHeight(hit.Point, hit.Normal, point)) > tolerance)
                    return false;
            }
            for (int k = 0; k < 4; k++)
            {
                var sample = k == 0 ? (left ? input.LeftHeelHit : input.RightHeelHit)
                    : k == 1 ? (left ? input.LeftToeHit : input.RightToeHit)
                    : k == 2 ? (left ? input.LeftInnerHit : input.RightInnerHit)
                    : (left ? input.LeftOuterHit : input.RightOuterHit);
                if (sample.Valid == 0 || !math.all(math.isfinite(sample.Point)) || !math.all(math.isfinite(sample.Normal))
                    || math.length(sample.Normal - hit.Normal) > normalTolerance
                    || math.abs(sample.Point.y - SupportPlaneHeight(hit.Point, hit.Normal, sample.Point)) > tolerance)
                    return false;
            }
            return true;
        }

        /// <summary>A complete footprint spanning a step above rough-ground scale belongs to the
        /// established stair/step planner. Missing support, deep drops and wall faces never qualify.</summary>
        public static bool IsBeyondRoughSoleRise(in UHPAFootGaitState foot, bool left,
            in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            float leg = body.MinimumLegReach;
            float threshold = (settings.RoughGroundHeightFraction + .002f) * leg;
            float minimumNormalY = math.cos(math.radians(settings.FootholdSlopeDegrees));
            bool raised = false;
            for (int k = 0; k < 5; k++)
            {
                var hit = k == 0 ? (left ? input.LeftGroundHit : input.RightGroundHit)
                    : k == 1 ? (left ? input.LeftHeelHit : input.RightHeelHit)
                    : k == 2 ? (left ? input.LeftToeHit : input.RightToeHit)
                    : k == 3 ? (left ? input.LeftInnerHit : input.RightInnerHit)
                    : (left ? input.LeftOuterHit : input.RightOuterHit);
                float rise = hit.Point.y - foot.LiftoffPoint.y;
                if (hit.Valid == 0 || !math.all(math.isfinite(hit.Point)) || !math.all(math.isfinite(hit.Normal))
                    || hit.Normal.y < minimumNormalY
                    || !TerrainFoothold.WithinStepHeight(hit.Point.y, foot.LiftoffPoint.y, leg, settings)) return false;
                raised |= rise > threshold;
            }
            return raised;
        }

        public static bool CanReachFoothold(float3 point, float3 normal, bool left, float3 landingRoot,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            var foot = left ? state.LeftFoot : state.RightFoot;
            var limb = left ? body.LeftLeg : body.RightLeg;
            float3 limited = LimitLandingReach(point, normal, landingRoot, foot.Pivots,
                limb, body, settings, input, state.Mode == UHPAGaitMode.Run);
            float3 local = math.mul(math.inverse(input.RootRotation), point - landingRoot);
            float width = GaitMath.HipWidth(body);
            float halfWidth = width * settings.MinimumHalfWidthFraction;
            var other = left ? state.RightFoot : state.LeftFoot;
            float otherX = math.mul(math.inverse(input.RootRotation), other.ContactPosition - landingRoot).x;
            return math.distance(limited, point) <= .005f * body.MinimumLegReach
                && (left ? local.x <= math.min(-halfWidth, otherX - .5f * width)
                    : local.x >= math.max(halfWidth, otherX + .5f * width));
        }

        private static float KnownClearanceHeight(in UHPAFootGaitState foot, bool left,
            in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            float height = foot.LiftoffPoint.y;
            for (int k = 0; k < 5; k++)
            {
                var hit = k == 0 ? (left ? input.LeftGroundHit : input.RightGroundHit)
                    : k == 1 ? (left ? input.LeftHeelHit : input.RightHeelHit)
                    : k == 2 ? (left ? input.LeftToeHit : input.RightToeHit)
                    : k == 3 ? (left ? input.LeftInnerHit : input.RightInnerHit)
                    : (left ? input.LeftOuterHit : input.RightOuterHit);
                if (hit.Valid != 0 && !StepExceedsHeightLimit(hit.Point.y, foot.LiftoffPoint.y, body.MinimumLegReach, settings)) height = math.max(height, hit.Point.y);
            }
            var profile = left ? input.LeftSwingProfile : input.RightSwingProfile;
            if (profile.Valid != 0)
                for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    if (!StepExceedsHeightLimit(profile.Height(k), foot.LiftoffPoint.y, body.MinimumLegReach, settings)) height = math.max(height, profile.Height(k));
            return height;
        }

        private static void KeepSoleAboveHeight(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings settings, float height)
        {
            var posed = FootOutput(foot, limb, body, settings);
            quaternion sole = math.mul(posed.Rotation, math.inverse(limb.EndRotationInRoot));
            float lowest = float.MaxValue;
            for (int k = 0; k < 4; k++)
                lowest = math.min(lowest, (posed.Position + math.mul(sole,
                    FootClearance.SoleOffset(limb, settings.FootLengthHeightFraction * body.Height, k))).y);
            foot.ContactPosition.y += math.max(0f, height - lowest);
        }

        private static void BeginSupportRecovery(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            CaptureLiftoffCorrection(ref foot, limb, body, settings);
            foot.RecoveryRollRadians = foot.RollRadians;
            foot.LiftoffPoint = foot.ContactPosition;
            foot.LiftoffNormal = foot.Normal;
            foot.LiftoffRotation = foot.ContactRotation;
            foot.SwingProgress = 0f;
            foot.SwingSeconds = (1f - state.DutyFactor) / math.max(state.Frequency, settings.WalkFrequencyMin);
            foot.HeldLift = foot.HeldLiftProgress = 0f;
            foot.SwingOffset = 0f; foot.SwingOffsetBlend = 0f; foot.SwingTracked = 0;
            foot.RecoveringSupport = 1;
        }

        private static void RefineRecoveryLanding(ref UHPAFootGaitState foot, bool left, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            var measured = left ? input.LeftFoothold : input.RightFoothold;
            if (state.FreshProbes == 0 || foot.MeasuredLanding != 0 || measured.HasSample != 0) return;
            var hit = left ? input.LeftGroundHit : input.RightGroundHit;
            if (hit.Valid == 0 || UnsupportedLanding(foot, left, foot.LandingTarget, state, body, settings, input))
            {
                foot.TerrainRejected = foot.LandingUnsupported = 1;
                foot.TargetFrozen = 0;
                foot.RejectionHeight = math.max(foot.RejectionHeight, KnownClearanceHeight(foot, left, body, settings, input));
                return;
            }
            bool wasRejected = foot.TerrainRejected != 0;
            foot.TerrainRejected = foot.LandingUnsupported = 0;
            var limb = left ? body.LeftLeg : body.RightLeg;
            float along = foot.LandingShift, across = foot.LandingShiftSide;
            UpdateLandingShift(ref foot, left, input, limb, body, settings, state.StairTread);
            foot.LandingTarget += math.mul(input.RootRotation,
                new float3(foot.LandingShiftSide - across, 0, foot.LandingShift - along));
            if (math.distance(hit.Point.xz, foot.LandingTarget.xz) <= .005f * body.MinimumLegReach)
            {
                foot.LandingTarget.y = hit.Point.y;
                foot.LandingNormal = math.normalizesafe(hit.Normal, new float3(0, 1, 0));
                foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, limb, foot.LandingNormal, settings);
            }
            CaptureAnchors(ref foot, input);
            if (wasRejected) BeginSupportRecovery(ref foot, limb, state, body, settings);
        }

        private static void ApplyMeasuredFoothold(ref UHPAFootGaitState foot, bool left, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            var measured = left ? input.LeftFoothold : input.RightFoothold;
            // A proved isolated span owns its far-side landing. Repeated bumps are excluded by
            // perception and retain the measured-foothold path instead.
            if (state.FreshProbes == 0 || foot.Planted != 0 || foot.Obstacle.Valid != 0
                || input.TerrainObstacleHit.Valid != 0) return;
            var sampledGround = left ? input.LeftGroundHit : input.RightGroundHit;
            foot.RejectedFootprint = sampledGround.Valid != 0 ? sampledGround.Point.xz : foot.LandingTarget.xz;
            if (foot.TerrainRejected != 0)
                foot.RejectionHeight = math.max(foot.RejectionHeight, KnownClearanceHeight(foot, left, body, settings, input));
            if (measured.HasSample == 0)
            {
                var hit = left ? input.LeftGroundHit : input.RightGroundHit;
                var profile = left ? input.LeftSwingProfile : input.RightSwingProfile;
                bool rampSurface = input.GroundNormal.y < .9999f && hit.Valid != 0 && hit.Normal.y > .9999f
                    && math.abs(hit.Point.y - foot.LastPlantPosition.y) > settings.FootLiftFraction * body.MinimumLegReach;
                if ((foot.TerrainRejected != 0 || foot.MeasuredLanding != 0) && (rampSurface || state.StairEdgeValid != 0
                    || IsContinuousSlopeSupport(foot, left, body, input)
                    || IsBeyondRoughSoleRise(foot, left, body, settings, input)
                    || TerrainFoothold.IsStairProfile(profile, foot.LiftoffPoint.y,
                        hit.Valid != 0 ? hit.Point.y : foot.LandingTarget.y, body.MinimumLegReach, settings)))
                {
                    var stairLimb = left ? body.LeftLeg : body.RightLeg;
                    bool fresh = hit.Valid != 0 && math.distance(hit.Point.xz, foot.LandingTarget.xz) <= .005f * body.MinimumLegReach;
                    if (!fresh) return;
                    bool late = foot.SwingProgress >= settings.RetargetUntil;
                    if (late)
                    {
                        KeepSoleAboveHeight(ref foot, stairLimb, body, settings,
                            KnownClearanceHeight(foot, left, body, settings, input) + settings.FootholdClearanceFraction * body.MinimumLegReach);
                        BeginSupportRecovery(ref foot, stairLimb, state, body, settings);
                    }
                    foot.TerrainRejected = foot.MeasuredLanding = 0;
                    foot.TargetFrozen = foot.LandingUnsupported = 0;
                    foot.LandingTarget.y = hit.Point.y;
                    foot.LandingNormal = math.normalizesafe(hit.Normal, new float3(0, 1, 0));
                    foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, stairLimb, foot.LandingNormal, settings);
                    // The centre alone is insufficient: a toe can overlap the next tread. Correct the
                    // footprint before handing this open transfer to the normal stair rhythm.
                    UpdateLandingShift(ref foot, left, input, stairLimb, body, settings, state.StairTread);
                    Retarget(ref foot, left, state, body, settings, input, input.YawRate, false);
                    if (late) foot.TargetFrozen = 1;
                    CaptureAnchors(ref foot, input);
                }
                return;
            }
            var limb = left ? body.LeftLeg : body.RightLeg;
            // A query belongs to its exact footprint, never to a new step begun after collection.
            float tolerance = .005f * body.MinimumLegReach;
            if (math.distance(measured.SampleTarget.xz, foot.LandingTarget.xz) > tolerance) return;
            if (measured.Supported == 0)
            {
                float height = math.max(measured.ClearanceHeight, KnownClearanceHeight(foot, left, body, settings, input));
                foot.RejectionHeight = foot.TerrainRejected != 0 ? math.max(foot.RejectionHeight, height) : height;
                foot.TerrainRejected = 1;
                foot.LandingUnsupported = 1;
                foot.TargetFrozen = 0;
                return;
            }
            // A wall correction would invalidate the sampled footprint. Hold and search again instead
            // of committing an unmeasured position behind the wall's separating plane.
            var wallLanding = WallAvoidance.Landing(measured.Point,
                GaitMath.FootRotation(input.RootRotation, limb, measured.Normal, settings), limb, body, settings, input.Walls);
            if (math.distance(wallLanding, measured.Point) > tolerance)
            {
                foot.TerrainRejected = foot.LandingUnsupported = 1;
                foot.TargetFrozen = 0;
                return;
            }
            bool recover = foot.TerrainRejected != 0 && foot.SwingProgress >= settings.RetargetUntil;
            foot.TerrainRejected = 0;
            if (recover)
            {
                KeepSoleAboveHeight(ref foot, limb, body, settings,
                    foot.RejectionHeight + settings.FootholdClearanceFraction * body.MinimumLegReach);
                BeginSupportRecovery(ref foot, limb, state, body, settings);
            }
            if (measured.Adjusted == 0)
            {
                if (foot.LandingUnsupported != 0)
                {
                    foot.LandingTarget = measured.Point;
                    foot.LandingNormal = measured.Normal;
                    foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, limb, measured.Normal, settings);
                    foot.LandingUnsupported = 0;
                    foot.TargetFrozen = 1;
                    CaptureAnchors(ref foot, input);
                }
                float height = TerrainFoothold.FilterHeight(foot.LandingTarget.y, measured.Point.y,
                    body.MinimumLegReach, state.PreviousInput.DeltaTime > 0f ? state.PreviousInput.DeltaTime : input.DeltaTime, settings);
                if (math.abs(height - measured.Point.y) < settings.MicroTerrainFraction * body.MinimumLegReach)
                    foot.LandingTarget.y = height;
                CaptureAnchors(ref foot, input);
                return;
            }
            float speed = math.length(state.SmoothedVelocity);
            float remaining = (1f - foot.SwingProgress) * (1f - state.DutyFactor) * state.Stride / math.max(speed, .01f);
            float3 landingRoot = input.RootPosition + state.SmoothedVelocity * remaining;
            if (!CanReachFoothold(measured.Point, measured.Normal, left, landingRoot, state, body, settings, input))
            {
                foot.TerrainRejected = 1;
                foot.LandingUnsupported = 1;
                return;
            }
            // The footprint was measured before commitment. Keep it stable through touchdown rather
            // than re-running a reactive local search while the foot is almost on the rock.
            foot.LandingTarget = measured.Point;
            foot.LandingNormal = measured.Normal;
            foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, limb, measured.Normal, settings);
            foot.LandingUnsupported = 0;
            foot.TargetFrozen = 1;
            foot.MeasuredLanding = 1;
            CaptureAnchors(ref foot, input);
        }
    }
}
