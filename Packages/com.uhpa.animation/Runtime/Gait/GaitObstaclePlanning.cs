using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        internal static float3 ObstacleFootCorner(in UHPALimbData limb, float fallbackLength, int corner)
        {
            float3 low = new float3(float.MaxValue), high = new float3(float.MinValue);
            for (int point = 0; point < 4; point++)
            {
                float3 sole = FootClearance.SoleOffset(limb, fallbackLength, point);
                low = math.min(low, sole); high = math.max(high, sole);
            }
            high.y = math.max(0f, high.y);
            return new float3((corner & 1) == 0 ? low.x : high.x,
                (corner & 2) == 0 ? low.y : high.y, (corner & 4) == 0 ? low.z : high.z);
        }

        private static float ObstacleSoleRadius(in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float radius = 0f;
            float3 contact = limb.ContactReference - limb.EndReference;
            for (int k = 0; k < 8; k++) radius = math.max(radius,
                math.length((ObstacleFootCorner(limb, s.FootLengthHeightFraction * body.Height, k) - contact).xz));
            return radius;
        }

        private static void ObstacleSoleExtents(in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, quaternion soleFrame, float3 direction, out float leading, out float trailing)
        {
            leading = trailing = 0f;
            float3 contactOffset = limb.ContactReference - limb.EndReference;
            for (int k = 0; k < 8; k++)
            {
                float3 point = math.mul(soleFrame,
                    ObstacleFootCorner(limb, s.FootLengthHeightFraction * body.Height, k) - contactOffset);
                float along = math.dot(point, direction);
                leading = math.max(leading, along);
                trailing = math.max(trailing, -along);
            }
        }

        internal static void ObstacleSweepExtents(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, float3 direction)
        {
            bool executed = false;
            UHPAObstaclePlanner.TrySweep(ref executed, ref foot, limb, state, body, s, direction);
            if (executed) return;
            ObstacleSweepExtentsCore(ref foot, limb, state, body, s, direction);
        }

        internal static void ObstacleSweepExtentsCore(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, float3 direction)
        {
            float backward = GaitMath.BackwardWeight(state.SmoothedVelocity, state.PreviousInput.RootRotation, state.PreviousInput.GroundNormal);
            if (foot.ObstacleSweep.Reuse(foot, direction, backward, state.Mode == UHPAGaitMode.Run, s)) return;
            float leading = 0f, trailing = 0f, standingLeading = 0f, standingTrailing = 0f, previous = 0f, error = 0f, standingPrevious = 0f, standingError = 0f;
            // Bound the existing ankle-correction blend as well as the sole. SoleOffset alone is
            // ankle-relative and misses the moving contact-to-ankle correction during toe-off.
            for (int k = 0; k <= UHPASwingProfile.Samples * 2; k++)
            {
                float u = k / (UHPASwingProfile.Samples * 2f);
                var sample = foot;
                sample.Planted = 0; sample.ContactPosition = float3.zero; sample.SwingProgress = u;
                sample.ContactRotation = math.slerp(foot.LiftoffRotation, foot.LandingRotation, GaitMath.SmootherStep(u));
                float nominal = GaitMath.Roll(0f, state.DutyFactor, false, u, state.Mode == UHPAGaitMode.Run, backward, s, out _);
                nominal = math.lerp(nominal, math.radians(s.ObstacleToeUpDegrees), GaitMath.SwingLift(u, s.SwingPeak));
                float sampleMaximum = 0f, standingMaximum = 0f;
                for (int pose = 0; pose < 5; pose++)
                {
                    sample.Planted = (byte)(pose >= 2 && pose < 4 ? 1 : 0);
                    sample.RollRadians = pose == 0 ? nominal : pose == 1 ? foot.ObstacleLiftoffRoll
                        : pose == 4 ? math.lerp(-math.PI, math.PI, u)
                        : math.lerp(-math.radians(math.max(state.Mode == UHPAGaitMode.Run ? s.RunToeDegrees : s.WalkToeDegrees,
                            s.AnklePlantarflexionDegrees * math.saturate(foot.Obstacle.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f)))),
                            math.radians(state.Mode == UHPAGaitMode.Run ? s.RunHeelDegrees : s.WalkHeelDegrees), u);
                    sample.Pivot = GaitMath.RollPivot(sample.RollRadians);
                    if (pose >= 2 && pose < 4) sample.ContactRotation = pose == 2 ? foot.LiftoffRotation : foot.LandingRotation;
                    var output = FootOutput(sample, limb, body, s);
                    quaternion frame = math.mul(output.Rotation, math.inverse(limb.EndRotationInRoot));
                    for (int point = 0; point < 8; point++)
                    {
                        float along = math.dot(output.Position + math.mul(frame,
                            ObstacleFootCorner(limb, s.FootLengthHeightFraction * body.Height, point)), direction);
                        leading = math.max(leading, along); trailing = math.max(trailing, -along);
                        if (pose >= 2 && pose < 4) { standingLeading = math.max(standingLeading, along); standingTrailing = math.max(standingTrailing, -along); standingMaximum = math.max(standingMaximum, math.abs(along)); }
                        sampleMaximum = math.max(sampleMaximum, math.abs(along));
                    }
                }
                if (k > 0)
                {
                    error = math.max(error, math.abs(sampleMaximum - previous));
                    standingError = math.max(standingError, math.abs(standingMaximum - standingPrevious));
                }
                previous = sampleMaximum; standingPrevious = standingMaximum;
            }
            foot.ObstacleSweep.Standing = new float2(standingLeading + standingError, standingTrailing + standingError);
            foot.ObstacleLeading = leading + error;
            foot.ObstacleTrailing = trailing + error;
        }

        private static bool ValidObstacle(in UHPAObstacleSpan span) => span.Valid == 0
            || GaitMath.Finite(span.Near) && GaitMath.Finite(span.Far) && ValidNormal(span.Normal)
                && math.isfinite(span.Height) && span.Height >= 0f
                && math.isfinite(span.EdgeResolution) && span.EdgeResolution >= 0f
                && math.lengthsq((span.Far - span.Near).xz) > 1e-10f;

        /// <summary>Controller feedback is advisory: the host still owns root movement.</summary>
        public static UHPATerrainFeedback ObstacleFeedback(in UHPAGaitInput input)
        {
            var hit = input.TerrainObstacleHit;
            if (hit.Valid == 0) return default;
            return new UHPATerrainFeedback
            {
                Blocked = 1, Reason = UHPATerrainBlockedReason.ObstacleTooHigh,
                Point = hit.Point, Normal = hit.Normal, SuggestedAction = UHPATerrainAction.None
            };
        }

        // Isolated bumps return to the support plane. Stairs and continuous inclines keep the existing
        // tread planner. Both feet reserve their own takeoff/landing space (Chou & Draganich 1998).
        public static UHPATerrainFeedback ObstacleFeedback(in UHPAGaitInput input, in UHPABodyData body, in UHPAGaitSettings s)
        {
            var result = ObstacleFeedback(input);
            if (result.Blocked != 0) return result;
            for (int side = 0; side < 2; side++)
            {
                var span = side == 0 ? input.LeftObstacle : input.RightObstacle;
                if (span.Valid == 0) continue;
                bool high = span.Height > s.StepOverFraction * body.MinimumLegReach + .002f * body.MinimumLegReach;
                float width = math.distance(span.Near.xz, span.Far.xz);
                float sole = ObstacleSoleRadius(side == 0 ? body.LeftLeg : body.RightLeg, body, s);
                float reach = body.MinimumLegReach * s.LegExtensionLimit;
                // The absolute limb diameter proves impossibility without assuming a pelvis height.
                // ContactReference can include a rig-specific visual-origin/ankle offset; using it as
                // a hip-to-ankle height falsely blocked even a curb on Watcher. Actual far landings are
                // checked against the full posed reach envelope by PlanObstacleLanding below.
                float crossing = 2f * reach;
                if (!high && width + 2f * sole <= crossing)
                {
                    result = new UHPATerrainFeedback { Point = span.Near, Normal = span.Normal, SuggestedAction = UHPATerrainAction.StepOver };
                    continue;
                }
                return new UHPATerrainFeedback { Blocked = 1,
                    Reason = high ? UHPATerrainBlockedReason.ObstacleTooHigh : UHPATerrainBlockedReason.InsufficientLandingSpace,
                    Point = span.Near, Normal = span.Normal, SuggestedAction = UHPATerrainAction.None };
            }
            return result;
        }

        internal static float3 PlanObstacleLanding(ref UHPAFootGaitState foot, float3 target, bool left,
            in UHPAGaitState state, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, ref float3 landingRoot, bool neutral, out bool pairedAdmission)
        {
            pairedAdmission = false;
            var seen = left ? input.LeftObstacle : input.RightObstacle;
            if (seen.Valid == 0 && foot.Obstacle.Valid == 0) return target;
            bool executed = false;
            float3 result = target;
            UHPAObstaclePlanner.TryLanding(ref executed, ref foot, target, left, state, limb, body, s, input, ref landingRoot, neutral, ref result, ref pairedAdmission);
            if (executed) return result;
            return PlanObstacleLandingCore(ref foot, target, left, state, limb, body, s, input, ref landingRoot, neutral, out pairedAdmission);
        }

        internal static float3 PlanObstacleLandingCore(ref UHPAFootGaitState foot, float3 target, bool left,
            in UHPAGaitState state, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, ref float3 landingRoot, bool neutral, out bool pairedAdmission)
        {
            pairedAdmission = false;
            var seen = left ? input.LeftObstacle : input.RightObstacle;
            if (seen.Valid == 0 && foot.Obstacle.Valid == 0) return target;
            if (seen.Valid != 0 && seen.Height <= (s.StepOverFraction + .002f) * body.MinimumLegReach)
            {
                if (foot.Obstacle.Valid == 0) SetObstacleSwingCadence(ref foot, state, body, s, neutral);
                foot.Obstacle = seen;
            }
            var obstacle = foot.Obstacle;
            if (obstacle.Valid == 0) return target;
            float3 direction = math.normalizesafe((obstacle.Far - obstacle.Near) * new float3(1, 0, 1));
            ObstacleSoleExtents(limb, body, s, input.RootRotation, direction, out float neutralLeading, out float neutralTrailing);
            if (foot.ObstacleLeading <= 0f || state.FreshProbes != 0)
                ObstacleSweepExtents(ref foot, limb, state, body, s, direction);
            float leading = foot.ObstacleLeading, trailing = foot.ObstacleTrailing;
            float margin = s.ObstacleClearanceFraction * body.MinimumLegReach;
            float near = math.dot(obstacle.Near - target, direction);
            float far = math.dot(obstacle.Far - target, direction);
            if (math.dot(foot.LiftoffPoint - obstacle.Far, direction) >= neutralTrailing + margin - .002f * body.MinimumLegReach)
            {
                foot.Obstacle = default;
                return target;
            }
            // Preparation lands with a neutral sole, not the larger airborne toe-off envelope.
            // The arc-length path reserves the swept sole while lifting before carrying.
            float beforeMargin = math.max(foot.ObstacleSweep.Standing.x + margin, neutralLeading + (s.ObstacleSetbackFraction * body.MinimumLegReach) * math.saturate(obstacle.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f))
                + math.max(margin, s.VaultThighRadiusFraction * body.Height * math.saturate(obstacle.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f))));
            // A swing accepted as an ordinary landing keeps that decision: the ordinary target drifts
            // with the root during flight, and letting it cross the preparation threshold mid-swing moved
            // the landing back and switched the swing curve to a crossing curve (0.29 L foot jump in one
            // frame). Hold the boundary instead; the next step is planned from where this one lands.
            if (foot.Planted == 0 && foot.SwingProgress > 0f
                && math.dot(obstacle.Near - foot.LandingTarget, direction) > leading + margin - .002f * body.MinimumLegReach)
            {
                if (near <= leading + margin) target -= direction * (leading + margin - near);
                return target;
            }
            if (near > leading + margin) return target;
            float3 originalRoot = landingRoot;
            float tolerance = .002f * body.MinimumLegReach;
            float landingMargin = math.max(foot.ObstacleSweep.Standing.y + margin, neutralTrailing + s.ObstacleLandingSetbackFraction * body.MinimumLegReach * math.saturate(obstacle.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f)));
            float3 minimumAcross = target + direction * (far + landingMargin);
            minimumAcross.y = obstacle.Far.y;
            float3 across = minimumAcross;
            across.y = obstacle.Far.y;
            float3 reachable = across;
            bool supported = false;
            float crossingSpan = math.distance(obstacle.Near.xz, obstacle.Far.xz) + leading + trailing + 2f * margin;
            var other = left ? state.RightFoot : state.LeftFoot;
            float supportGap = math.dot(obstacle.Near - other.ContactPosition, direction);
            bool prepareFirst = supportGap > beforeMargin + margin
                || obstacle.EdgeResolution > margin;
            var otherLimb = left ? body.RightLeg : body.LeftLeg;
            var supportFoot = other;
            bool supportAtTouchdown = other.Planted != 0;
            prepareFirst |= !supportAtTouchdown;
            if (supportAtTouchdown)
            {
                float backward = GaitMath.BackwardWeight(state.SmoothedVelocity, input.RootRotation, input.GroundNormal);
                float nominalRoll = GaitMath.Roll(.5f, state.DutyFactor, true, 1f,
                    state.Mode == UHPAGaitMode.Run, backward, s, out _);
                // The ankle limit may already require more heel rise than the nominal phase.
                // Flattening that support in prediction invents an unreachable future root.
                supportFoot.RollRadians = math.min(other.RollRadians, nominalRoll);
                supportFoot.Pivot = GaitMath.RollPivot(supportFoot.RollRadians);
            }
            float3 supportAnkle = FootOutput(supportFoot, otherLimb, body, s).Position;
            if (!prepareFirst && supportAtTouchdown)
            {
                // After lead support, preserve the alternating gait instead of gathering both feet
                // at one back-edge landing. Half a same-foot stride is one alternate-foot step.
                float trailingSetback = landingMargin;
                if (math.dot(other.ContactPosition - obstacle.Far, direction) > 0f)
                {
                    float desiredSpeed = input.ObstacleDesiredSpeed > 0f ? input.ObstacleDesiredSpeed : math.length(state.SmoothedVelocity);
                    float legLength = body.MinimumLegReach;
                    float froude = desiredSpeed * desiredSpeed / (s.Gravity * legLength);
                    GaitMath.StrideAndFrequency(desiredSpeed, froude, legLength, false,
                        math.mul(math.inverse(input.RootRotation), direction * desiredSpeed), s, out float stride, out _);
                    trailingSetback = math.max(trailingSetback,
                        math.dot(other.ContactPosition - obstacle.Far, direction) + .25f * stride);
                }
                for (int candidate = 0; candidate < 2; candidate++)
                {
                    float setback = candidate == 0 ? trailingSetback : foot.ObstacleSweep.Standing.y + margin;
                    float3 candidateTarget = target + direction * (far + setback); candidateTarget.y = obstacle.Far.y;
                    var accepted = foot; accepted.LandingTarget = candidateTarget;
                    accepted.LandingRotation = GaitMath.SurfaceRotation(input.RootRotation, limb.EndRotationInRoot, new float3(0, 1, 0));
                    accepted.LandingNormal = new float3(0, 1, 0);
                    if (TryObstacleMeeting(accepted, left, state, body, s, input.RootPosition, input.RootRotation,
                        out float3 meetingRoot, out float3 meetingPelvis)
                        && meetingPelvis.y >= -s.MaxPelvisDropFraction * body.MinimumLegReach
                        && ObstacleMeetingClear(accepted, left, state, body, s, input.RootRotation, meetingRoot, meetingPelvis))
                    {
                        landingRoot = meetingRoot;
                        float speed = input.ObstacleDesiredSpeed > 0f ? input.ObstacleDesiredSpeed
                            : math.max(math.length(state.SmoothedVelocity), s.WalkStrideMinFraction * body.MinimumLegReach * s.WalkFrequencyMin);
                        foot.SwingSeconds = math.max(foot.SwingSeconds, math.distance(input.RootPosition.xz, landingRoot.xz)
                            / (speed * math.max(1f - foot.SwingProgress, 1e-5f)));
                        foot.TargetFrozen = 1;
                        pairedAdmission = true;
                        return candidateTarget;
                    }
                }
                prepareFirst = true;
            }
            // Prefer the ordinary landing if both legs can reach; otherwise try just beyond the back.
            // The overlap of posed reach envelopes determines extra crossing time, without resetting phase.
            for (int candidate = 0; !prepareFirst && candidate < 2; candidate++)
            {
                landingRoot = originalRoot;
                if (candidate != 0) across = minimumAcross;
                reachable = LimitLandingReach(across, new float3(0, 1, 0), landingRoot,
                    foot.Pivots, limb, body, s, input, state.Mode == UHPAGaitMode.Run);
                for (int k = 0; k < 4; k++)
                {
                    float correction = math.dot(across - reachable, direction);
                    landingRoot += direction * correction;
                    if (supportAtTouchdown)
                        landingRoot = RootInsideSupport(landingRoot, direction, supportAnkle, otherLimb, state, body, s, input.RootRotation, input.RootPosition);
                    float ahead = math.dot(landingRoot - input.RootPosition, direction);
                    if (ahead < 0f) landingRoot -= direction * ahead;
                    reachable = LimitLandingReach(across, new float3(0, 1, 0), landingRoot,
                        foot.Pivots, limb, body, s, input, state.Mode == UHPAGaitMode.Run);
                }
                float3 supportedRoot = RootInsideSupport(landingRoot, direction, supportAnkle, otherLimb, state, body, s, input.RootRotation, input.RootPosition);
                supported = !supportAtTouchdown || math.distance(supportedRoot.xz, landingRoot.xz) <= tolerance;
                if (supported && math.dot(reachable - obstacle.Far, direction) >= landingMargin - tolerance) break;
            }
            // A preparatory step stops before the obstacle until the far landing is reachable.
            // Never accept a clipped target on the box top or on its vertical face.
            if (prepareFirst || !supported || math.dot(reachable - obstacle.Far, direction) < landingMargin - tolerance)
            {
                landingRoot = originalRoot;
                target += direction * (near - beforeMargin);
                target.y = obstacle.Near.y;
                // Preparation also waits for the support overlap instead of extrapolating through it.
                for (int k = 0; k < 4; k++)
                {
                    float3 prepReach = LimitLandingReach(target, new float3(0, 1, 0), landingRoot,
                        foot.Pivots, limb, body, s, input, state.Mode == UHPAGaitMode.Run);
                    landingRoot += direction * math.dot(target - prepReach, direction);
                    if (supportAtTouchdown)
                        landingRoot = RootInsideSupport(landingRoot, direction, supportAnkle, otherLimb, state, body, s, input.RootRotation, input.RootPosition);
                    float ahead = math.dot(landingRoot - input.RootPosition, direction);
                    if (ahead < 0f) landingRoot -= direction * ahead;
                }
            }
            else
            {
                float speed = input.ObstacleDesiredSpeed > 0f ? input.ObstacleDesiredSpeed : math.length(state.SmoothedVelocity);
                float minimumPace = s.WalkStrideMinFraction * body.MinimumLegReach * s.WalkFrequencyMin;
                float seconds = math.max(0f, math.dot(landingRoot - input.RootPosition, direction)) / math.max(speed, minimumPace);
                foot.SwingSeconds = math.max(foot.SwingSeconds, seconds / math.max(1f - foot.SwingProgress, 1e-4f));
                target = across;
                foot.TargetFrozen = 1;
            }
            return target;
        }

        private static float3 RootInsideSupport(float3 root, float3 direction, float3 ankle,
            in UHPALimbData leg, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, quaternion rotation, float3 currentRoot)
        {
            float3 offset = state.PelvisOffsetInRoot;
            offset.y = -s.MaxPelvisDropFraction * body.MinimumLegReach;
            float3 hip = math.mul(rotation, body.HipsReference + offset
                + math.mul(state.PelvisRotation, leg.UpperReference - body.HipsReference));
            float3 delta = root + hip - ankle;
            float along = math.dot(delta, direction);
            float reach = s.LegExtensionLimit * body.MinimumLegReach;
            float physicalRadius = math.sqrt(math.max(0f, reach * reach - math.lengthsq(delta) + along * along));
            float acceptedAlong = math.abs(math.dot(currentRoot + hip - ankle, direction));
            // The reserve limits future advance; it must not reject an already accepted, physically
            // reachable root. A foot can cross while the motor waits at this support boundary.
            float radius = math.max(math.max(0f, physicalRadius - s.ObstacleClearanceFraction * body.MinimumLegReach),
                math.min(physicalRadius, acceptedAlong));
            return root + direction * (math.clamp(along, -radius, radius) - along);
        }

        /// <summary>Keep the accepted transfer running if the host briefly waits inside the support
        /// envelope. Planted contacts stay world anchored; this is not a gait reset.</summary>
        public static bool ObstacleTransferActive(in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s)
        {
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                if (foot.Obstacle.Valid == 0) continue;
                var other = side == 0 ? state.RightFoot : state.LeftFoot;
                float3 along = math.normalizesafe((foot.Obstacle.Far - foot.Obstacle.Near) * new float3(1, 0, 1));
                var ownLeg = side == 0 ? body.LeftLeg : body.RightLeg;
                var otherLeg = side == 0 ? body.RightLeg : body.LeftLeg;
                ObstacleSoleExtents(ownLeg, body, s, math.mul(foot.ContactRotation, math.inverse(ownLeg.EndRotationInRoot)),
                    along, out _, out float ownTrailing);
                ObstacleSoleExtents(otherLeg, body, s, math.mul(other.ContactRotation, math.inverse(otherLeg.EndRotationInRoot)),
                    along, out _, out float otherTrailing);
                float margin = s.ObstacleClearanceFraction * body.MinimumLegReach;
                float tolerance = .002f * body.MinimumLegReach;
                if (foot.Planted == 0 || other.Planted == 0
                    || math.dot(foot.ContactPosition - foot.Obstacle.Far, along) < ownTrailing + margin - tolerance
                    || math.dot(other.ContactPosition - foot.Obstacle.Far, along) < otherTrailing + margin - tolerance) return true;
            }
            return false;
        }

        private static void SetObstacleSwingCadence(ref UHPAFootGaitState foot, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, bool neutral)
        {
            float speed = math.length(state.SmoothedVelocity);
            if (neutral || speed < s.IdleSpeedFraction * math.sqrt(s.Gravity * body.MinimumLegReach)) return;
            // Match the distance-driven cycle and Retarget's prediction, not clamped cadence telemetry.
            foot.SwingSeconds = (1f - state.DutyFactor) * state.Stride / speed;
        }

        private static float ObstaclePhaseAdvance(in UHPAGaitState state, in UHPAGaitSettings s, float dt)
        {
            float seconds = 0f;
            if (state.LeftFoot.Planted == 0) seconds = state.LeftFoot.SwingSeconds;
            if (state.RightFoot.Planted == 0) seconds = math.max(seconds, state.RightFoot.SwingSeconds);
            if (seconds <= 0f) return dt * math.max(state.Frequency, s.WalkFrequencyMin);
            // Running can have two airborne feet: neither accepted transfer may be shortened by the other.
            return dt * (1f - state.DutyFactor) / math.max(seconds, .01f);
        }

        /// <summary>Optional controller motor bound during a step-over. Clip proposed horizontal root
        /// travel against measured planted-leg reach, leaving room for the profile's clearance margin.
        /// No physics reads; animation continues the accepted transfer while the host waits.</summary>
        public static float3 ConstrainObstacleRoot(float3 current, float3 proposed, quaternion rotation,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float2 travel = (proposed - current).xz;
            float a = math.lengthsq(travel);
            if (a < 1e-12f || !ObstacleTransferActive(state, body, s)) return proposed;
            // Paired hips are recomputed from world-anchored ankles after actor travel. Their root
            // offset cancels that travel; applying the old-offset reach cap would count it twice.
            if (PlannedObstacleRoot(current, ref proposed, state, s)) return proposed;
            proposed = ConstrainObstacleSupportGeometry(current, proposed, rotation, state, body, s);
            travel = (proposed - current).xz; a = math.lengthsq(travel);
            if (a < 1e-12f) return proposed;
            float allowed = 1f;
            for (int side = 0; side < 2; side++)
            {
                var foot = side == 0 ? state.LeftFoot : state.RightFoot;
                if (foot.Planted == 0) continue;
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                float3 ankle = FootOutput(foot, leg, body, s).Position;
                float3 offset = state.PelvisOffsetInRoot;
                offset.y = -s.MaxPelvisDropFraction * body.MinimumLegReach;
                float3 hip = math.mul(rotation, body.HipsReference + offset
                    + math.mul(state.PelvisRotation, leg.UpperReference - body.HipsReference));
                float vertical = current.y + hip.y - ankle.y;
                float reach = s.LegExtensionLimit * body.MinimumLegReach;
                // Same reserve as RootInsideSupport: roll and pelvis can change after the motor tick.
                float radius = math.max(0f, math.sqrt(math.max(0f, reach * reach - vertical * vertical))
                    - s.ObstacleClearanceFraction * body.MinimumLegReach);
                float2 delta = (current + hip - ankle).xz;
                float b = math.dot(delta, travel), c = math.lengthsq(delta) - radius * radius;
                if (c > 0f && b < 0f) continue;
                float exit = (-b + math.sqrt(math.max(0f, b * b - a * c))) / a;
                allowed = math.min(allowed, math.saturate(exit));
            }
            proposed.xz = current.xz + travel * allowed;
            return proposed;
        }

        // Reach clipping may move a preparatory target toward the body and onto the obstacle.
        // Keep the complete sole on one side and report that the controller must stop advancing.
        private static float3 ProtectObstacleLanding(ref UHPAFootGaitState foot, float3 target,
            in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, float3 landingRoot, bool running)
        {
            var obstacle = foot.Obstacle;
            if (obstacle.Valid == 0) return target;
            float3 direction = math.normalizesafe((obstacle.Far - obstacle.Near) * new float3(1, 0, 1));
            quaternion frame = math.mul(foot.LandingRotation, math.inverse(limb.EndRotationInRoot));
            ObstacleSoleExtents(limb, body, s, frame, direction, out float leading, out float trailing);
            leading = math.max(foot.ObstacleSweep.Standing.x, leading + s.ObstacleSetbackFraction * body.MinimumLegReach * math.saturate(obstacle.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f)) + math.max(0f, s.VaultThighRadiusFraction * body.Height * math.saturate(obstacle.Height / math.max(s.StepOverFraction * body.MinimumLegReach, 1e-6f)) - s.ObstacleClearanceFraction * body.MinimumLegReach));
            trailing = math.max(trailing, foot.ObstacleSweep.Standing.y);
            float margin = s.ObstacleClearanceFraction * body.MinimumLegReach;
            float near = math.dot(target - obstacle.Near, direction);
            float far = math.dot(target - obstacle.Far, direction);
            float tolerance = .002f * body.MinimumLegReach;
            if (near <= -leading - margin + tolerance || far >= trailing + margin - tolerance) return target;
            target -= direction * (near + leading + margin);
            target.y = obstacle.Near.y;
            float3 reachable = LimitLandingReach(target, new float3(0, 1, 0), landingRoot,
                foot.Pivots, limb, body, s, input, running);
            if (math.dot(reachable - obstacle.Near, direction) <= -leading - margin + tolerance)
                return reachable;
            foot.ObstacleBlocked = 1;
            return target;
        }

        internal static void CollectObstacleFeedback(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s)
        {
            if (state.TerrainFeedback.Blocked != 0) return;
            for (int side = 0; side < 2; side++)
            {
                ref var moving = ref (side == 0 ? ref state.LeftFoot : ref state.RightFoot);
                ref var support = ref (side == 0 ? ref state.RightFoot : ref state.LeftFoot);
                var plan = side == 0 ? state.LeftObstacleCurve.PairPlan : state.RightObstacleCurve.PairPlan;
                if (moving.Planted != 0 || plan.Valid == 0 || moving.Obstacle.Valid == 0
                    || math.any(plan.Takeoff != moving.LiftoffPoint) || math.any(plan.Landing != moving.LandingTarget)
                    || math.any(plan.SupportPosition != support.ContactPosition)) continue;
                // Admission now proves this preparation contact can support the accepted transfer.
                // Its old stop flag must not freeze the controller behind the predicted landing root.
                moving.ObstacleBlocked = 0;
                var span = support.Obstacle;
                float3 along = math.normalizesafe((plan.Far - plan.Near) * new float3(1, 0, 1));
                float tolerance = span.EdgeResolution + moving.Obstacle.EdgeResolution + s.ObstacleClearanceFraction * body.MinimumLegReach;
                if (span.Valid != 0 && math.abs(span.Height - plan.Height) <= .002f * body.MinimumLegReach
                    && math.abs(math.dot(span.Near - plan.Near, along)) <= tolerance
                    && math.abs(math.dot(span.Far - plan.Far, along)) <= tolerance)
                    support.ObstacleBlocked = 0;
            }
            var foot = state.LeftFoot.ObstacleBlocked != 0 ? state.LeftFoot : state.RightFoot;
            if (foot.ObstacleBlocked == 0 || foot.Obstacle.Valid == 0) return;
            state.TerrainFeedback = new UHPATerrainFeedback { Blocked = 1,
                Reason = UHPATerrainBlockedReason.InsufficientLandingSpace, Point = foot.Obstacle.Near,
                Normal = foot.Obstacle.Normal, SuggestedAction = UHPATerrainAction.None };
        }

        private static float3 StopBeforeObstacle(float3 target, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            var hit = input.TerrainObstacleHit;
            if (hit.Valid == 0) return target;
            float3 outward = math.normalizesafe(hit.Normal * new float3(1, 0, 1));
            float margin = ObstacleSoleRadius(limb, body, s) + s.ObstacleClearanceFraction * body.MinimumLegReach;
            float distance = math.dot(target - hit.Point, outward);
            if (distance < margin)
            {
                target += outward * (margin - distance);
                target.y = input.GroundPoint.y;
            }
            return target;
        }

        // Toe-up is a ground-relative preference, while the ankle bound is shin-relative. A lifted
        // trailing shin can be almost horizontal; forcing +10 degrees there folded the actual ankle.
        internal static void ConstrainObstacleAnkle(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            // A swing that began with an obstacle in view (ObstacleLeading is reset at every swing start)
            // keeps the obstacle ankle bound after its span is passed: the catch-up step that follows a
            // crossing is long and measured 47 deg actual dorsiflexion on the mannequin without it.
            if (foot.Planted != 0 || (foot.ObstacleLeading <= 0f && state.LeftFoot.Obstacle.Valid == 0 && state.RightFoot.Obstacle.Valid == 0
                && input.TerrainObstacleHit.Valid == 0 && state.TerrainFeedback.Blocked == 0)) return;
            bool executed = false;
            UHPAObstaclePlanner.TryAnkle(ref executed, ref foot, limb, state, body, s, input);
            if (executed) return;
            ConstrainObstacleAnkleCore(ref foot, limb, state, body, s, input);
        }

        internal static void ConstrainObstacleAnkleCore(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            // A swing that began with an obstacle in view (ObstacleLeading is reset at every swing start)
            // keeps the obstacle ankle bound after its span is passed: the catch-up step that follows a
            // crossing is long and measured 47 deg actual dorsiflexion on the mannequin without it.
            if (foot.Planted != 0 || (foot.ObstacleLeading <= 0f && state.LeftFoot.Obstacle.Valid == 0 && state.RightFoot.Obstacle.Valid == 0
                && input.TerrainObstacleHit.Valid == 0 && state.TerrainFeedback.Blocked == 0)) return;
            float reserve = math.radians(s.RollRateDegrees / IntegrationHz);
            float minimum = -math.radians(s.AnklePlantarflexionDegrees) + reserve;
            float maximum = math.radians(s.AnkleDorsiflexionDegrees) - reserve;
            float3 along = math.normalizesafe((foot.Obstacle.Far - foot.Obstacle.Near) * new float3(1, 0, 1));
            for (int iteration = 0; iteration < UHPASwingProfile.Samples; iteration++)
            {
                float angle = Dorsiflexion(foot, limb, state, body, s, input, input.RootPosition);
                float error = math.clamp(angle, minimum, maximum) - angle;
                if (math.abs(error) > 1e-5f)
                {
                    var probe = foot; probe.RollRadians += reserve;
                    float derivative = (Dorsiflexion(probe, limb, state, body, s, input, input.RootPosition) - angle) / math.max(reserve, 1e-5f);
                    if (math.abs(derivative) < 1e-3f) derivative = 1f;
                    float range = maximum - minimum;
                    foot.RollRadians += math.clamp(error / derivative, -range, range);
                }
                var output = FootOutput(foot, limb, body, s);
                quaternion frame = math.mul(output.Rotation, math.inverse(limb.EndRotationInRoot));
                float lift = 0f;
                for (int k = 0; foot.Obstacle.Valid != 0 && k < 8; k++)
                {
                    float3 point = output.Position + math.mul(frame,
                        ObstacleFootCorner(limb, s.FootLengthHeightFraction * body.Height, k));
                    if (math.dot(point - foot.Obstacle.Near, along) < 0f || math.dot(point - foot.Obstacle.Far, along) > 0f) continue;
                    lift = math.max(lift, foot.Obstacle.Near.y + foot.Obstacle.Height
                        + s.ObstacleClearanceFraction * body.MinimumLegReach - point.y);
                }
                if (lift > 0f)
                {
                    foot.ContactPosition.y += lift;
                    foot.HeldLift += lift; foot.HeldLiftProgress = foot.SwingProgress;
                }
                float sideways = ConstrainObstacleInnerReach(ref foot, limb, state, body, s, input);
                if (math.abs(error) <= 1e-5f && lift <= 0f && sideways <= 0f) break;
            }
        }

        /// <summary>Spatial envelope for an isolated obstacle, dilated by the measured whole sole.
        /// The lead peaks late and trail early because each crosses the same world-space obstacle.
        /// Heights and widths come from probes, not a universal apex-time constant.</summary>
        public static float StepOverLift(in UHPAObstacleSpan obstacle, float3 liftoff, float3 landing,
            float halfSole, float clearance, float blend)
            => StepOverLift(obstacle, liftoff, landing, halfSole, halfSole, clearance, blend);

        internal static float StepOverLift(in UHPAObstacleSpan obstacle, float3 liftoff, float3 landing,
            float leading, float trailing, float clearance, float blend)
        {
            if (obstacle.Valid == 0) return 0f;
            float3 direction = math.normalizesafe((obstacle.Far - obstacle.Near) * new float3(1, 0, 1));
            float length = math.dot(landing - liftoff, direction);
            if (length <= 1e-5f) return 0f;
            float near = math.dot(obstacle.Near - liftoff, direction) - leading;
            float far = math.dot(obstacle.Far - liftoff, direction) + trailing;
            if (near >= length || far <= 0f) return 0f;
            float position = blend * length;
            // Smoothly reach full height before the leading sole crosses the near face and retain it
            // until the trailing sole clears the far face. The remaining run-up/run-out sets timing.
            float up = GaitMath.SmootherStep(position / math.max(near, 1e-5f));
            float down = GaitMath.SmootherStep((length - position) / math.max(length - far, 1e-5f));
            float floor = math.lerp(liftoff.y, landing.y, blend);
            float top = obstacle.Near.y + obstacle.Height;
            return math.max(0f, top + clearance - floor) * math.min(up, down);
        }
    }
}
