using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        private static void InitializeFoot(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, bool left)
        {
            foot = default;
            foot.Pivots = left ? input.LeftPivots : input.RightPivots;
            foot.Planted = 1;
            foot.ContactPosition = Neutral(limb, body, s, input, left, out var normal);
            foot.ContactRotation = GaitMath.FootRotation(input.RootRotation, limb, normal, s);
            foot.Normal = normal;
            foot.LiftoffPoint = foot.LandingTarget = foot.ContactPosition;
            foot.LastPlantPosition = foot.ContactPosition;
            foot.LiftoffRotation = foot.LandingRotation = foot.ContactRotation;
            foot.LiftoffNormal = foot.LandingNormal = normal;
            CaptureAnchors(ref foot, input);
        }

        private static float3 Neutral(in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, bool left, out float3 normal)
        {
            float3 point = limb.ContactReference;
            float width = GaitMath.HipWidth(body) * s.MinimumHalfWidthFraction;
            point.x = left ? math.min(point.x, -width) : math.max(point.x, width);
            float3 contact = ProjectFoot(input.RootPosition + math.mul(input.RootRotation, point), input, left, out normal);
            return WallAvoidance.Landing(contact, GaitMath.FootRotation(input.RootRotation, limb, normal, s), limb, body, s, input.Walls);
        }

        private static float3 ProjectFoot(float3 point, in UHPAGaitInput input, bool left, out float3 normal)
        {
            var hit = left ? input.LeftGroundHit : input.RightGroundHit;
            normal = hit.Valid != 0 ? math.normalize(hit.Normal) : input.GroundNormal;
            return GaitMath.Project(point, hit.Valid != 0 ? hit.Point : input.GroundPoint, normal);
        }

        // spec §6: predict half a stance and half a swing, then freeze the support-local target.
        private static void Retarget(ref UHPAFootGaitState foot, bool left, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float yawRate, bool neutral)
        {
            var limb = left ? body.LeftLeg : body.RightLeg;
            foot.ObstacleBlocked = 0;
            float3 target;
            float3 normal;
            float3 landingRoot = input.RootPosition;
            bool pairedAdmission = false;
            float3 pairedTarget = default;
            var landingInput = input;
            if (neutral)
            {
                // Turning on the spot: aim at the neutral stance of the body as it will be at touchdown
                // (a step lasts the swing share of 2 x TurnStepRadians / yaw rate), so the foot lands on
                // its own side of the turned body rather than where the body faced at liftoff.
                float cycleSeconds = 2f * GaitMath.TurnStepRadians / math.max(math.abs(yawRate), 1e-3f);
                float remaining = (1f - foot.SwingProgress) * (1f - state.DutyFactor) * cycleSeconds;
                float3 up = math.normalizesafe(input.GroundNormal, new float3(0, 1, 0));
                landingInput.RootRotation = math.mul(quaternion.AxisAngle(up, yawRate * remaining), input.RootRotation);
                target = Neutral(limb, body, s, landingInput, left, out normal);
            }
            else
            {
                float3 c = limb.ContactReference;
                // Phase advances by distance/stride; the cadence telemetry can be clamped independently.
                float speed = math.length(state.SmoothedVelocity);
                float cycleSeconds = state.Stride / math.max(speed, .01f);
                float stanceTime = state.DutyFactor * cycleSeconds;
                float swingTime = (1f - state.DutyFactor) * cycleSeconds;
                float remainingSwingTime = (1f - foot.SwingProgress) * swingTime;
                landingRoot += state.SmoothedVelocity * remainingSwingTime;
                float3 localVelocity = math.mul(math.inverse(input.RootRotation), state.SmoothedVelocity);
                float3 deltaVelocity = math.mul(math.inverse(input.RootRotation),
                    state.SmoothedVelocity - state.PreviousSmoothedVelocity);
                quaternion turn = quaternion.RotateY(yawRate * swingTime * .5f);
                // c + half a stance is relative to the root AT landing, not the root at the last retarget.
                float hipHeight = body.HipsReference.y
                    - .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
                float3 point = c + localVelocity * (remainingSwingTime + stanceTime * .5f) + math.mul(turn, c) - c
                    + s.CapturePointGain * deltaVelocity * math.sqrt(math.max(0f, hipHeight) / s.Gravity);
                float width = GaitMath.HipWidth(body);
                point.x = left ? math.min(point.x, -width * s.MinimumHalfWidthFraction)
                    : math.max(point.x, width * s.MinimumHalfWidthFraction);
                // A lateral lead must also clear the other material contact, not just the moving centre line.
                var other = left ? state.RightFoot : state.LeftFoot;
                float otherX = math.mul(math.inverse(input.RootRotation), other.ContactPosition - input.RootPosition).x;
                point.x = left ? math.min(point.x, otherX - .5f * width)
                    : math.max(point.x, otherX + .5f * width);
                float3 world = OnTread(input.RootPosition + math.mul(input.RootRotation, point), ref foot, other, limb,
                    left ? body.RightLeg : body.LeftLeg, state, body, s, input, landingRoot);
                // Terrain §2: shifted along the walking direction until the whole sole rests on one tread.
                world += math.mul(input.RootRotation, new float3(foot.LandingShiftSide, 0f, foot.LandingShift));
                world = PlanObstacleLanding(ref foot, world, left, state, limb, body, s, input, ref landingRoot, neutral, out pairedAdmission);
                if (pairedAdmission) pairedTarget = world;
                target = ProjectFoot(world, input, left, out normal);
            }
            if (neutral)
            {
                target = PlanObstacleLanding(ref foot, target, left, state, limb, body, s, input, ref landingRoot, true, out pairedAdmission);
                if (pairedAdmission) pairedTarget = target;
            }
            if (neutral && foot.SettleStepsRemaining > 1)
                target = math.lerp(foot.LiftoffPoint, target, .5f);
            // The hit was probed at the previous target. Moved further than half a foot (across a riser), its
            // height belongs to another tread: keep the previous height until the host probes the new spot.
            // Taking it made the landing jump 0.6 m for one frame and back (110 g at the foot up stairs).
            var hit = left ? input.LeftGroundHit : input.RightGroundHit;
            if (foot.Planted == 0 && hit.Valid != 0
                && math.length((target - hit.Point).xz) > GaitMath.FootHalfLength(limb, s, body))
            {
                target.y = foot.LandingTarget.y;
                normal = foot.LandingNormal;
            }
            // A confirmed obstacle span owns the floor landing even if the old target hit its top.
            if (foot.Obstacle.Valid != 0) { target.y = foot.Obstacle.Near.y; normal = new float3(0, 1, 0); }
            // Terrain §3: a surface more than StepOverFraction of the leg above the support (the higher of the
            // liftoff and the other planted foot) is a wall, not a step: the landing stays on the support level (the landing shift then moves it back off the
            // wall). Walking up to a cube 0.9 H high the foot was planted on its top, 1.3 m up, and the swing
            // lifted it 1.9 m to get there.
            var stepOverOther = left ? state.RightFoot : state.LeftFoot;
            foot.StepOverBase = stepOverOther.Planted != 0 ? math.max(foot.LiftoffPoint.y, stepOverOther.ContactPosition.y) : foot.LiftoffPoint.y;
            if (foot.Planted == 0 && StepExceedsHeightLimit(target.y, foot.StepOverBase, body.MinimumLegReach, s))
            {
                target.y = foot.StepOverBase;
                normal = math.mul(input.RootRotation, new float3(0, 1, 0));
            }
            // A deep drop is not a stair. Planting the leading foot on its bottom while the host still
            // stood on top pulled the pelvis down by the entire ledge height before flight began.
            foot.LandingUnsupported = (byte)(foot.TerrainRejected != 0 || UnsupportedLanding(foot, left, target, state, body, s, input) ? 1 : 0);
            if (foot.LandingUnsupported != 0)
            {
                target.y = foot.StepOverBase;
                normal = math.mul(input.RootRotation, new float3(0, 1, 0));
            }
            target = VaultCycle.HurdleApproachLanding(target, limb, body, s, input);
            // Exact paired admission includes the common pelvis XZ offset. The ordinary root-only
            // reach plane would rewrite that proved endpoint; final terrain filters still run below.
            if (!pairedAdmission || math.any(target != pairedTarget))
                target = LimitLandingReach(target, normal, landingRoot, foot.Pivots, limb, body, s, input,
                    state.Mode == UHPAGaitMode.Run);
            target = ProtectObstacleLanding(ref foot, target, limb, body, s, input, landingRoot, state.Mode == UHPAGaitMode.Run);
            target = StopBeforeObstacle(target, limb, body, s, input);
            target = WallAvoidance.Landing(target, GaitMath.FootRotation(landingInput.RootRotation, limb, normal, s), limb, body, s, input.Walls);
            var foothold = left ? input.LeftFoothold : input.RightFoothold;
            if (foothold.HasSample != 0 && math.abs(target.y - foot.LandingTarget.y) < s.MicroTerrainFraction * body.MinimumLegReach)
            {
                target.y = TerrainFoothold.FilterHeight(foot.LandingTarget.y, target.y, body.MinimumLegReach, input.DeltaTime, s);
                normal = TerrainFoothold.FilterNormal(foot.LandingNormal, normal,
                    GaitMath.FootHalfLength(limb, s, body), body.MinimumLegReach, input.DeltaTime, s);
            }
            foot.LandingTarget = target;
            foot.LandingNormal = normal;
            foot.LandingRotation = GaitMath.FootRotation(landingInput.RootRotation, limb, normal, s);
            CaptureAnchors(ref foot, input);
        }

        private static bool UnsupportedLanding(in UHPAFootGaitState foot, bool left, float3 target,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            if (input.HasGroundedSample == 0 || input.Grounded == 0) return false;
            var hit = left ? input.LeftGroundHit : input.RightGroundHit;
            var limb = left ? body.LeftLeg : body.RightLeg;
            bool fresh = hit.Valid != 0 && math.distance(target.xz, hit.Point.xz) <= GaitMath.FootHalfLength(limb, s, body);
            // Losing a query or moving away from its sampled point cannot create support over a known gap.
            if (!fresh) return foot.LandingUnsupported != 0;
            float tolerance = .005f * body.MinimumLegReach;
            // The boundary itself is a drop too. At exactly half a leg, trying to step to its bottom
            // pitched the departing toe through the lip before the host had left the platform.
            if (foot.StepOverBase - hit.Point.y < s.StepOverFraction * body.MinimumLegReach - tolerance) return false;
            // A long descending step can lose half a leg of height on a continuous slope. That is
            // still support, not a ledge. Compare the actual planes with the existing sole tolerance;
            // a parallel lower platform has a different plane and must still be treated as a drop.
            float3 normal = math.normalizesafe(foot.LiftoffNormal, new float3(0f, 1f, 0f));
            float3 groundNormal = math.normalizesafe(input.GroundNormal, new float3(0f, 1f, 0f));
            float3 hitNormal = math.normalizesafe(hit.Normal);
            // At a crest the trailing foot left the flat top while the grounded host already rides
            // the slope. Its current support plane is equally valid evidence of continuous ground.
            if (math.abs(math.dot(hit.Point - foot.LiftoffPoint, normal)) <= tolerance
                    && math.length(normal - hitNormal) * body.MinimumLegReach <= tolerance
                || math.abs(math.dot(hit.Point - input.GroundPoint, groundNormal)) <= tolerance
                    && math.length(groundNormal - hitNormal) * body.MinimumLegReach <= tolerance)
                return false;
            var profile = left ? input.LeftSwingProfile : input.RightSwingProfile;
            if (ConnectedSupportPlanes(foot, hit, profile, tolerance)) return false;
            // Reversing on a known plateau must plan the first down-step before the root crosses
            // the nosing. A lone ledge cannot create this memory, and its spatial bounds cannot
            // authorize an unseen edge farther along the same infinite grid.
            if (input.HasSupportTransport == 0
                && !StepExceedsHeightLimit(state.StairMemory.UpperHeight,
                    state.StairMemory.UpperHeight - state.StairMemory.Rise, body.MinimumLegReach, s)
                && IsRememberedStepDown(state.StairMemory, foot.LiftoffPoint, hit.Point, body.MinimumLegReach, tolerance))
                return false;
            // A controller already following a grounded ramp is descending supported terrain,
            // even before the repeated tread grid is reacquired after a plateau. Allow one reachable
            // step down; a true walk-off still has a flat support normal or an airborne controller.
            float3 relativeVelocity = input.ActualVelocity
                - (input.HasSupportTransport != 0 ? input.SupportVelocity : float3.zero);
            if (relativeVelocity.y < 0f && math.dot(groundNormal.xz, relativeVelocity.xz) > 0f
                && !StepExceedsHeightLimit(foot.LiftoffPoint.y, hit.Point.y, body.MinimumLegReach, s))
                return false;
            var other = left ? state.RightFoot : state.LeftFoot;
            // A descending foot advances two risers from its own liftoff, but only one from the other
            // support. A single observed cliff can update StairRise before the old grid expires; that
            // cliff must not authorize itself as a stair whose next tread is within walking reach.
            bool nextTread = state.StairEdgeValid != 0 && state.StairTread > 0f && state.StairRise > 0f
                && state.StairRise <= s.StepOverFraction * body.MinimumLegReach + tolerance
                && other.Planted != 0 && other.ContactPosition.y - hit.Point.y >= -tolerance
                && other.ContactPosition.y - hit.Point.y <= state.StairRise + tolerance;
            return !nextTread;
        }

        // A crest or slope-to-floor transition has two connected planes. Matching the measured
        // profile to their lower/upper envelope proves continuity even before the host crosses it.
        // Parallel planes on opposite sides of a cliff cannot satisfy both endpoint checks.
        private static bool ConnectedSupportPlanes(in UHPAFootGaitState foot, in UHPAGroundHit hit,
            in UHPASwingProfile profile, float tolerance)
        {
            if (profile.Valid == 0 || foot.LiftoffNormal.y <= 1e-3f || hit.Normal.y <= 1e-3f) return false;
            if (profile.HasSampleChord != 0
                && (math.distance(profile.SampleStart.xz, foot.LiftoffPoint.xz) > tolerance
                    || math.distance(profile.SampleEnd.xz, hit.Point.xz) > tolerance)) return false;
            float endOnStart = SupportPlaneHeight(foot.LiftoffPoint, foot.LiftoffNormal, hit.Point);
            float startOnEnd = SupportPlaneHeight(hit.Point, hit.Normal, foot.LiftoffPoint);
            bool lower = foot.LiftoffPoint.y <= startOnEnd + tolerance && hit.Point.y <= endOnStart + tolerance;
            bool upper = foot.LiftoffPoint.y >= startOnEnd - tolerance && hit.Point.y >= endOnStart - tolerance;
            if (!lower && !upper) return false;
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float3 point = profile.HasSampleChord != 0
                    ? math.lerp(profile.SampleStart, profile.SampleEnd, UHPASwingProfile.Parameter(k))
                    : math.lerp(foot.LiftoffPoint, hit.Point, UHPASwingProfile.Parameter(k));
                float a = SupportPlaneHeight(foot.LiftoffPoint, foot.LiftoffNormal, point);
                float b = SupportPlaneHeight(hit.Point, hit.Normal, point);
                if (math.abs(profile.PerceptionHeight(k) - (lower ? math.min(a, b) : math.max(a, b))) > tolerance) return false;
            }
            return true;
        }

        private static float SupportPlaneHeight(float3 anchor, float3 normal, float3 point)
            => anchor.y - math.dot(normal.xz, point.xz - anchor.xz) / normal.y;

        /// <summary>
        /// Terrain §5 footstep planning on a known flight: the landing goes on the tread right after the
        /// other foot's, in the walking direction, with its sole centred on it. Phase-based placement alone
        /// (to the nearest tread) failed on stations 4 and 5, which the user saw: the offset between the
        /// body and the stair grid is set by the first step onto the flight and stays, and where it put the
        /// phase landings near a tread boundary, millimetres decided between the right tread and the other
        /// foot's (or, with a stride error, the one after). Choosing the tread by index makes one tread per
        /// step hold by construction.
        /// <para>Out of reach: going up, the heel may overhang the nosing behind (overhanging a drop-off is
        /// allowed, terrain §5; people climb steep stairs on the forefoot), so the reach limit may pull the
        /// landing back by up to half the foot. Beyond that, or going down (pulling back would put the heel
        /// into the riser above), the landing falls back to the centre of the tread the phase-planned landing
        /// is on. The landing shift still corrects whatever the sole probes find wrong on top of either.</para>
        /// <para>The first step onto a flight can put the chosen tread up to a tread ahead of the body, and
        /// with the stride at exactly two treads the body never caught up (the next tread then stayed at the
        /// edge of reach going down). The lead is stored for the stride to absorb (see GaitCycle).</para>
        /// </summary>
        private static float3 OnTread(float3 candidate, ref UHPAFootGaitState foot, in UHPAFootGaitState other,
            in UHPALimbData limb, in UHPALimbData otherLimb, in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, float3 landingRoot)
        {
            foot.StairLead = 0f;
            foot.StepToSpacing = 0f;
            float period = state.StairTread;
            float half = GaitMath.FootHalfLength(limb, s, body);
            // Treads shorter than the foot are not stepped one per step (the estimate is floored there).
            if (state.StairEdgeValid == 0 || period <= 0f || state.StairTreadMax < 2f * half) return candidate;
            float3 travel = state.SmoothedVelocity * new float3(1, 0, 1);
            if (math.lengthsq(travel) < 1e-6f) return candidate;
            float along = math.dot(math.normalize(travel), state.StairUphill);
            // Only walking up or down the flight (within 45 deg of its direction).
            if (math.abs(along) < math.SQRT2 * .5f) return candidate;
            float direction = math.sign(along);
            float3 uphill = state.StairUphill;
            // Tread n spans [n, n + 1) periods from the stored edge along the uphill direction; positions are
            // of the mid-sole (the contact point can sit near an edge while the sole is well on its tread).
            float current = math.dot(candidate - state.StairEdge, uphill)
                + MidSole(foot.LandingTarget, foot.LandingRotation, limb, body, s, uphill);
            float nearest = (math.floor(current / period) + .5f) * period;
            float3 fallback = candidate + uphill * (nearest - current);
            if (other.Planted == 0) return fallback;
            float otherAt = math.dot(other.ContactPosition - state.StairEdge, uphill)
                + MidSole(other.ContactPosition, other.ContactRotation, otherLimb, body, s, uphill);
            float3 facing = math.mul(input.RootRotation, new float3(0, 0, 1)) * new float3(1, 0, 1);
            bool sideways = math.lengthsq(facing) > 1e-6f
                && math.abs(math.dot(math.normalize(travel), math.normalize(facing))) < math.SQRT2 * .5f;
            if (sideways)
            {
                // Walking sideways the feet do not pass each other: "the tread after the other foot's" put the
                // trailing foot ahead of the leading one, the feet crossed, and the swing separation shoved the
                // foot 0.55 m along the flight into a step. Sideways on stairs people step-to: the leading foot
                // (the one ahead in the walking direction) goes one tread beyond the trailing foot's, and the
                // trailing foot joins it on that tread, side by side. One tread beyond the other foot's, not
                // its own liftoff tread: when the flight is found the leading foot is often a tread ahead
                // already (the steps before are planned flat), and one more put it two treads from the other.
                float liftAt = math.dot(foot.LiftoffPoint - state.StairEdge, uphill)
                    + MidSole(foot.LiftoffPoint, foot.LandingRotation, limb, body, s, uphill);
                bool leading = direction * (liftAt - otherAt) >= 0f;
                // Side by side: the contacts half a hip width apart (the swing separation's clearance) where
                // the tread holds both soles that way, else as near to it as the soles allow: never closer than
                // edge to edge (their probe margins apart), never wider than the tread. The contact point need
                // not be mid-sole (calibrated sole points can put it near one edge), so the soles' real extents
                // toward and away from each other decide what fits. Where not even edge to edge fits, each foot keeps a tread of its own and the
                // leading foot moves on from its own tread.
                SoleSpan(foot.LandingTarget, foot.LandingRotation, limb, body, s, uphill, out float low, out float high);
                SoleSpan(other.ContactPosition, other.ContactRotation, otherLimb, body, s, uphill, out float otherLow, out float otherHigh);
                // Extents toward the other foot (inner) and away from it (outer), for this foot as leading or
                // trailing along the walking direction.
                float ownToward = leading ? (direction > 0f ? -low : high) : (direction > 0f ? high : -low);
                float ownAway = leading ? (direction > 0f ? high : -low) : (direction > 0f ? -low : high);
                float otherToward = leading ? (direction > 0f ? otherHigh : -otherLow) : (direction > 0f ? -otherLow : otherHigh);
                float otherAway = leading ? (direction > 0f ? -otherLow : otherHigh) : (direction > 0f ? otherHigh : -otherLow);
                // Judged on the tread estimate (the middle of its bounds): right after the flight is found the
                // lower bound can sit a profile spacing short of the true depth, and judged on it the two soles
                // never fitted (the leading foot then moved on from its own tread, two treads from the other).
                // A sole edge that does end up over a riser is moved off it by the side probes.
                float widest = period - ownAway - otherAway, narrowest = ownToward + otherToward;
                float spacing = math.clamp(.5f * GaitMath.HipWidth(body), narrowest, math.max(narrowest, widest));
                bool both = narrowest <= widest;
                // Which tread each foot stands on, from its height: a foot planted before the flight was found
                // can overhang a nosing, within the edge uncertainty, and its place along the grid then put it
                // a tread low (the leading foot went two treads below the other going down).
                float liftTread = TreadOf(foot.LiftoffPoint.y, liftAt, period, state);
                float otherTread = TreadOf(other.ContactPosition.y, otherAt, period, state);
                float tread = leading ? (both ? otherTread : liftTread) + direction : otherTread - (both ? 0f : direction);
                // On the top plateau equal heights alias different horizontal treads. A trailing
                // sole on a narrow tread must still advance; otherwise it swings in place until the
                // grid expires, then replans across the final riser with stale height samples.
                if (!both) tread = direction * math.max(direction * tread, direction * liftTread + 1f);
                float target;
                if (both)
                {
                    // The pair's extent, from the trailing contact, centred on the tread.
                    float own = leading ? direction * spacing : 0f;
                    float partner = leading ? 0f : direction * spacing;
                    float pairLow = math.min(own + low, partner + otherLow), pairHigh = math.max(own + high, partner + otherHigh);
                    target = (tread + .5f) * period + own - .5f * (pairLow + pairHigh);
                    foot.StepToSpacing = spacing;
                }
                else target = (tread + .5f) * period - .5f * (low + high);
                float at = math.dot(candidate - state.StairEdge, uphill);
                // As walking forward, a planned landing ahead of the phase-planned one is absorbed by the stride
                // (see GaitCycle): without it the body stayed up to a tread from its feet. Compared between
                // pair centres: the phase plans each foot about its hip, step-to about the pair's middle, and
                // taken per foot the difference read as a lead of opposite sign for each foot.
                float hipSide = math.dot(math.mul(input.RootRotation, new float3(limb.UpperReference.x - body.HipsReference.x, 0f, 0f)), uphill);
                // A narrow tread holds one foot; the pair then rests a tread apart. Its centre
                // still needs the half-tread offset, otherwise alternating feet demand opposite cadences.
                float pairSide = (leading ? .5f : -.5f) * direction * (both ? spacing : period);
                foot.StairLead = ((target - pairSide) - (at - hipSide)) * direction;
                return candidate + uphill * (target - at);
            }
            if (HighStairStepTo(state.StairRise, body.MinimumLegReach, s))
                return HighStairLanding(candidate, ref foot, other, state, direction, current, otherAt);
            float next = (math.floor(otherAt / period) + direction + .5f) * period;
            float3 planned = candidate + uphill * (next - current);
            planned.y = other.ContactPosition.y + direction * state.StairRise;
            float3 limited = LimitLandingReach(planned, new float3(0, 1, 0), landingRoot, foot.Pivots, limb, body, s,
                input, state.Mode == UHPAGaitMode.Run);
            float pull = math.dot((planned - limited) * new float3(1, 0, 1), uphill * direction);
            float allowed = direction > 0f ? half : 0f;
            allowed += math.max(0f, .5f * (state.StairTreadMin - 2f * half)) + 1e-3f;
            if (pull > allowed) return fallback;
            foot.StairLead = (next - current) * direction;
            return planned - uphill * direction * math.max(0f, pull);
        }

        // Grid index of the tread under a planted foot: from its height over the edge's tread where the rise is
        // known, else from its place along the grid.
        private static float TreadOf(float height, float along, float period, in UHPAGaitState state)
            => state.StairRise > 0f ? math.round((height - state.StairEdgeHeight) / state.StairRise) : math.floor(along / period);

        private static float MidSole(float3 contact, quaternion rotation, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, float3 direction)
        {
            SoleSpan(contact, rotation, limb, body, s, direction, out float low, out float high);
            return .5f * (low + high);
        }

        // The extent of the sole probes (heel, toe, inner and outer edge, LandingSolePoints) along a horizontal
        // direction, relative to the contact point. Along the foot it runs from heel to toe; across it, from
        // edge to edge (the heel-toe middle alone put a sideways foot's centre at its contact point).
        private static void SoleSpan(float3 contact, quaternion rotation, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, float3 direction, out float low, out float high)
        {
            var pose = new UHPAFootGaitState { LandingTarget = contact, LandingRotation = rotation };
            GaitCycle.LandingSolePoints(pose, limb, body, s, out var heel, out var toe, out var inner, out var outer);
            float a = math.dot(heel - contact, direction), b = math.dot(toe - contact, direction);
            float c = math.dot(inner - contact, direction), d = math.dot(outer - contact, direction);
            low = math.min(math.min(a, b), math.min(c, d));
            high = math.max(math.max(a, b), math.max(c, d));
        }

        private static float3 LimitLandingReach(float3 contact, float3 normal, float3 landingRoot,
            in UHPAFootPivotOverride pivots, in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, bool running)
        {
            float3 up = math.mul(input.RootRotation, new float3(0, 1, 0));
            // Intersect each material-pivot reach sphere with the sampled ground plane.
            // This preserves surface contact while accounting for the ankle's heel/flat/toe trajectory.
            for (int i = 0; i < 3; i++)
            {
                var landing = new UHPAFootGaitState
                {
                    ContactPosition = contact, Normal = normal, Planted = 1,
                    ContactRotation = GaitMath.FootRotation(input.RootRotation, limb, normal, s),
                    Pivot = i == 0 ? UHPAFootPivot.Heel : i == 1 ? UHPAFootPivot.Ankle : UHPAFootPivot.Toe,
                    RollRadians = i == 0 ? math.radians(running ? s.RunHeelDegrees : s.WalkHeelDegrees)
                        : i == 1 ? 0f : -math.radians(running ? s.RunToeDegrees : s.WalkToeDegrees),
                    Pivots = pivots
                };
                float support = math.dot(contact - landingRoot - math.mul(input.RootRotation, limb.ContactReference), up);
                float3 hip = landingRoot + math.mul(input.RootRotation, limb.UpperReference
                    + new float3(0, support - s.MaxPelvisDropFraction * body.MinimumLegReach, 0));
                float3 ankleOffset = FootOutput(landing, limb, body, s).Position - contact;
                float3 sphereCenter = hip - ankleOffset;
                float planeDistance = math.dot(sphereCenter - contact, normal);
                float reach = s.LegExtensionLimit * body.MinimumLegReach;
                float radius = math.sqrt(math.max(0f, reach * reach - planeDistance * planeDistance));
                float3 center = sphereCenter - normal * planeDistance;
                float3 delta = contact - center;
                float distance = math.length(delta);
                if (distance > radius) contact = center + delta * (radius / distance);
            }
            return contact;
        }

        private static void LimitStoppingLanding(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, bool running)
        {
            if (foot.Planted != 0) return;
            foot.LandingTarget = LimitLandingReach(foot.LandingTarget, foot.LandingNormal,
                input.RootPosition, foot.Pivots, limb, body, s, input, running);
            foot.LandingTarget = ProtectObstacleLanding(ref foot, foot.LandingTarget, limb, body, s,
                input, input.RootPosition, running);
            CaptureAnchors(ref foot, input);
        }

        private static void BeginSwing(ref UHPAFootGaitState foot, bool left, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float yaw, bool neutral)
        {
            CaptureLiftoffCorrection(ref foot, left ? body.LeftLeg : body.RightLeg, body, s);
            foot.Planted = 0;
            foot.TargetFrozen = 0;
            foot.MeasuredLanding = foot.TerrainRejected = foot.RecoveringSupport = 0;
            foot.RejectionHeight = foot.ContactPosition.y;
            foot.RejectedFootprint = foot.ContactPosition.xz;
            foot.LandingUnsupported = 0;
            foot.SwingProgress = 0f;
            foot.LandingShift = 0f;
            foot.LandingShiftSide = 0f;
            foot.StepOverBase = foot.ContactPosition.y;
            foot.StepToSpacing = 0f;
            foot.HeldLift = foot.HeldLiftProgress = 0f;
            foot.SwingOffset = float3.zero;
            foot.SwingOffsetBlend = 0f;
            foot.SwingTracked = 0;
            if (!neutral) foot.Obstacle = default;
            foot.ObstacleBlocked = 0;
            foot.ObstaclePrelift = 0;
            foot.ObstacleLeading = foot.ObstacleTrailing = 0f;
            foot.ObstacleLiftoffRoll = foot.RollRadians;
            foot.ObstacleTouchdownRoll = GaitMath.TouchdownRoll(state.Mode == UHPAGaitMode.Run,
                GaitMath.BackwardWeight(state.SmoothedVelocity, input.RootRotation, input.GroundNormal), s);
            foot.SwingSeconds = (1f - state.DutyFactor) / math.max(state.Frequency, s.WalkFrequencyMin);
            if (state.LeftFoot.Obstacle.Valid != 0 || state.RightFoot.Obstacle.Valid != 0
                || input.LeftObstacle.Valid != 0 || input.RightObstacle.Valid != 0)
                SetObstacleSwingCadence(ref foot, state, body, s, neutral);
            foot.LiftoffPoint = foot.ContactPosition;
            foot.LiftoffRotation = foot.ContactRotation;
            foot.LiftoffNormal = foot.Normal;
            Retarget(ref foot, left, state, body, s, input, yaw, neutral);
        }

        /// <summary>
        /// Terrain §2: if the surface under the heel (toe) of the landing pose stands above the landing
        /// contact by more than the sole clearance margin, a riser is behind the heel (ahead of the toe):
        /// move the landing away from it by a quarter sole length per update until the sole is supported.
        /// </summary>
        private static void UpdateLandingShift(ref UHPAFootGaitState foot, bool left, in UHPAGaitInput input,
            in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings s, float tread)
        {
            if (foot.MeasuredLanding != 0) return;
            var contact = left ? input.LeftGroundHit : input.RightGroundHit;
            if (contact.Valid == 0) return;
            // Below the terrain acceptance (no sole point more than 0.003 L under the surface, spec §9), so
            // an accepted landing meets it: at a concave floor-to-slope corner the heel hung 2.6 mm (0.0034 L)
            // under the floor with the former 0.005 L.
            float tolerance = .002f * body.MinimumLegReach;
            float half = GaitMath.FootHalfLength(limb, s, body);
            float step = .5f * half;
            float bound0 = math.max(2f * half, tread);
            // Terrain §3: the planned landing is over a wall (its probe is above the step-over height): move it
            // back, along the walking direction, until it is in front of the wall.
            if (StepExceedsHeightLimit(contact.Point.y, math.max(foot.StepOverBase, foot.LiftoffPoint.y), body.MinimumLegReach, s))
            {
                foot.LandingShift = math.clamp(foot.LandingShift - step, -bound0, bound0);
                return;
            }
            // Compared with the hit under the contact, probed in the same frame at the same planned landing:
            // the probes agree with each other even when the stored target height is stale (comparing with
            // the target made the shift chase an old height off the flight).
            float3 up = math.normalizesafe(contact.Normal, new float3(0, 1, 0));
            quaternion toRoot = math.inverse(input.RootRotation);
            // Away from every raised sole probe (heel, toe, inner and outer edge), in the root's horizontal
            // plane: heel raised moves forward, toe raised back, as before, and a riser under the side of the
            // sole (walking sideways or across a flight) moves the landing sideways.
            float2 away = 0f, first = 0f;
            for (int k = 0; k < 4; k++)
            {
                var hit = k == 0 ? (left ? input.LeftHeelHit : input.RightHeelHit)
                    : k == 1 ? (left ? input.LeftToeHit : input.RightToeHit)
                    : k == 2 ? (left ? input.LeftInnerHit : input.RightInnerHit)
                    : (left ? input.LeftOuterHit : input.RightOuterHit);
                if (hit.Valid == 0 || math.dot(hit.Point - contact.Point, up) <= tolerance) continue;
                float3 local = math.mul(toRoot, hit.Point - contact.Point);
                float2 direction = -math.normalizesafe(local.xz);
                if (math.all(first == 0f)) first = direction;
                away += direction;
            }
            if (math.all(first == 0f)) return;
            // Opposite probes both raised (a pit narrower than the sole): keep the first one's way out.
            float2 shift = step * (math.lengthsq(away) > .25f ? math.normalize(away) : first);
            // Bounded to one foot length, or one tread when stairs are known (a whole-tread shift always
            // reaches a tread), either way: beyond that the stride, not the shift, must change.
            float bound = math.max(2f * half, tread);
            foot.LandingShiftSide = math.clamp(foot.LandingShiftSide + shift.x, -bound, bound);
            foot.LandingShift = math.clamp(foot.LandingShift + shift.y, -bound, bound);
        }

        private static bool ObstaclePairMatches(in UHPAFootGaitState foot, in UHPAObstacleSwingCurve curve)
            => foot.Obstacle.Valid != 0 && curve.PairPlan.Valid != 0
                && math.all(curve.PairPlan.Takeoff == foot.LiftoffPoint)
                && math.all(curve.PairPlan.Landing == foot.LandingTarget);

        private static bool ObstacleClockMatches(in UHPAFootGaitState foot, in UHPAObstacleSwingCurve curve)
            => ObstaclePairMatches(foot, curve) && curve.RollCurve.IsValid
                && foot.SwingProgress >= curve.RollCurve.StartProgress
                && foot.SwingProgress >= curve.PairPlan.Progress;

        /// <summary>Preparation resumes ordinary stance; a proved crossing retains its support gate.</summary>
        public static byte ObstacleCompletedClockPhase(in UHPAFootGaitState foot, in UHPAObstacleSwingCurve curve,
            float scheduledPhase, float dutyFactor)
        {
            if (scheduledPhase >= dutyFactor) return 3;
            return (byte)(ObstaclePairMatches(foot, curve)
                && math.dot(foot.LandingTarget - foot.Obstacle.Far,
                    (foot.Obstacle.Far - foot.Obstacle.Near) * new float3(1, 0, 1)) > 0f ? 2 : 0);
        }

        private static void PlantObstacleFoot(ref UHPAFootGaitState foot, ref UHPAObstacleSwingCurve curve,
            in UHPAGaitInput input)
        {
            Plant(ref foot, input);
            curve.PreparationReady = (byte)(foot.Obstacle.Valid != 0 && !ObstaclePairMatches(foot, curve)
                && math.dot(foot.ContactPosition - foot.Obstacle.Near,
                    (foot.Obstacle.Far - foot.Obstacle.Near) * new float3(1, 0, 1)) < 0f ? 1 : 0);
        }

        /// <summary>Reacquire obstacle route ownership without replacing a matching physical clock.</summary>
        public static void ActivateObstacleClock(in UHPAFootGaitState foot, ref UHPAObstacleSwingCurve curve)
        {
            if (!ObstacleClockMatches(foot, curve)) curve.PairProgress = foot.SwingProgress;
            curve.PairTransfer = 1;
        }

        /// <summary>Advance the physical transfer clock and its matching cached geometric clock.</summary>
        public static float AdvanceObstacleClock(ref UHPAFootGaitState foot, ref UHPAObstacleSwingCurve curve, float deltaTime)
        {
            bool matching = ObstacleClockMatches(foot, curve);
            if (!matching)
            {
                // Recovery and a new swing can retain the preceding transfer's cache. Its scalar
                // clock has no meaning on the new chord; resume identity time at the live pose.
                curve.PairProgress = foot.SwingProgress;
            }
            curve.PairProgress = math.min(1f, curve.PairProgress
                + math.max(0f, deltaTime) / math.max(foot.SwingSeconds, .01f));
            float progress = matching ? curve.RollCurve.GeometryProgress(curve.PairProgress) : curve.PairProgress;
            foot.SwingProgress = math.max(foot.SwingProgress, progress);
            return foot.SwingProgress;
        }

        private static void CycleFoot(ref UHPAFootGaitState foot, bool left, ref UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float yaw, float yawDelta)
        {
            ApplyMeasuredFoothold(ref foot, left, state, body, s, input);
            if (foot.RecoveringSupport != 0)
            {
                if (left) state.LeftObstacleCurve.PairTransfer = 0; else state.RightObstacleCurve.PairTransfer = 0;
                RefineRecoveryLanding(ref foot, left, state, body, s, input);
                ref var recoveryCurve = ref (left ? ref state.LeftObstacleCurve : ref state.RightObstacleCurve);
                if (foot.TerrainRejected == 0)
                {
                    AdvanceObstacleClock(ref foot, ref recoveryCurve, input.DeltaTime);
                }
                EvaluateSwing(ref foot, left, ref state, body, s, left ? input.LeftSwingProfile : input.RightSwingProfile, left ? body.LeftLeg : body.RightLeg);
                if (foot.SwingProgress >= 1f && foot.LandingUnsupported == 0)
                    PlantObstacleFoot(ref foot, ref recoveryCurve, input);
                return;
            }
            float phase = math.frac(state.Phase + (left ? 0f : .5f));
            var otherSupport = left ? state.RightFoot : state.LeftFoot;
            var otherPlan = left ? state.RightObstacleCurve.PairPlan : state.LeftObstacleCurve.PairPlan;
            if (foot.Planted != 0 && otherSupport.Planted == 0 && otherPlan.Valid != 0
                && math.all(otherPlan.SupportPosition == foot.ContactPosition)
                && math.all(otherPlan.Landing == otherSupport.LandingTarget))
            {
                // A grounded transfer retains its material support even if a run/walk duty change
                // moves the generic stance boundary. The support flattens before its next toe-off.
                foot.Phase = 0f;
                return;
            }
            foot.Phase = phase;
            ref var pairCurve = ref (left ? ref state.LeftObstacleCurve : ref state.RightObstacleCurve);
            ref var supportingCurve = ref (left ? ref state.RightObstacleCurve : ref state.LeftObstacleCurve);
            if (foot.Planted != 0 && otherSupport.Planted != 0 && supportingCurve.PreparationReady != 0)
            {
                // One admission attempt belongs to this real support exchange, not to every frame.
                // Reuse all landing filters and then prove the final pair before changing the live foot.
                supportingCurve.PreparationReady = 0;
                var span = otherSupport.Obstacle;
                float3 along = (span.Far - span.Near) * new float3(1, 0, 1);
                if (span.Valid != 0 && math.dot(foot.ContactPosition - span.Near, along) < 0f
                    && math.dot(otherSupport.ContactPosition - span.Near, along) < 0f)
                {
                    var candidate = foot;
                    BeginSwing(ref candidate, left, state, body, s, input, yaw, false);
                    var candidatePlan = pairCurve.PairPlan;
                    CacheObstaclePair(ref candidatePlan, ref candidate, left, state, body, s);
                    if (candidatePlan.Valid != 0)
                    {
                        foot = candidate; pairCurve.PairPlan = candidatePlan;
                        pairCurve.RollCurve.Invalidate(); pairCurve.PreparationReady = 0;
                        pairCurve.PairTransfer = 1; pairCurve.PairProgress = 0f;
                    }
                }
            }
            // A completed preparation clock must not hold the trail foot for another cycle after
            // the lead foot has landed. The support exchange owns this liftoff, regardless of duty.
            if (ObstacleTrailReady(foot, left ? state.RightFoot : state.LeftFoot, body, s))
            {
                BeginSwing(ref foot, left, state, body, s, input, yaw, false);
                pairCurve.PreparationReady = 0;
                pairCurve.PairTransfer = 1; pairCurve.PairProgress = 0f;
            }
            if (pairCurve.PairTransfer == 1 && foot.Planted != 0)
                pairCurve.PairTransfer = ObstacleCompletedClockPhase(foot, pairCurve, phase, state.DutyFactor);
            if (pairCurve.PairTransfer == 2)
            {
                foot.Phase = 0f;
                if (phase >= state.DutyFactor) pairCurve.PairTransfer = 3;
                return;
            }
            if (pairCurve.PairTransfer == 3)
            {
                if (phase < state.DutyFactor) pairCurve.PairTransfer = 0;
                else { foot.Phase = 0f; return; }
            }
            var firstSeenSpan = left ? input.LeftObstacle : input.RightObstacle;
            if (pairCurve.PairTransfer == 0 && foot.Planted == 0 && (foot.Obstacle.Valid != 0
                || firstSeenSpan.Valid != 0 && firstSeenSpan.Height <= (s.StepOverFraction + .002f) * body.MinimumLegReach))
            {
                // Obstacle time is physical swing time. A changing run/walk duty factor must not
                // plant a partially completed transfer merely because the cycle boundary moved.
                ActivateObstacleClock(foot, ref pairCurve);
            }
            bool pairActive = pairCurve.PairTransfer == 1;
            float pairGeometry = foot.SwingProgress;
            if (pairActive)
            {
                pairGeometry = AdvanceObstacleClock(ref foot, ref pairCurve, input.DeltaTime);
                phase = state.DutyFactor + (1f - state.DutyFactor) * pairCurve.PairProgress;
            }
            if (foot.Planted == 0 && UnsupportedLanding(foot, left, foot.LandingTarget, state, body, s, input))
            {
                foot.TargetFrozen = 0;
                foot.LandingUnsupported = 1;
                foot.LandingTarget.y = foot.StepOverBase;
            }
            if (phase >= state.DutyFactor)
            {
                bool turnOnly = math.length(state.SmoothedVelocity)
                    < s.IdleSpeedFraction * math.sqrt(s.Gravity * body.MinimumLegReach);
                if (foot.Planted != 0)
                {
                    pairCurve.PreparationReady = 0;
                    BeginSwing(ref foot, left, state, body, s, input, yaw, turnOnly);
                }
                float u = pairActive ? pairGeometry : (phase - state.DutyFactor) / (1f - state.DutyFactor);
                foot.SwingProgress = math.max(foot.SwingProgress, u);
                // A cached previous obstacle can leave the lookahead only after this swing began.
                // New batched evidence outranks target freezing; do not land on the next obstacle.
                var newlySeen = left ? input.LeftObstacle : input.RightObstacle;
                if (foot.Obstacle.Valid == 0 && newlySeen.Valid != 0
                    && newlySeen.Height <= (s.StepOverFraction + .002f) * body.MinimumLegReach)
                {
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    float3 along = math.normalizesafe((newlySeen.Far - newlySeen.Near) * new float3(1, 0, 1));
                    ObstacleSoleExtents(leg, body, s, input.RootRotation, along, out float leading, out float trailing);
                    float margin = s.ObstacleClearanceFraction * body.MinimumLegReach;
                    if (math.dot(foot.LiftoffPoint - newlySeen.Far, along) < trailing + margin - .002f * body.MinimumLegReach)
                    {
                        bool safeBefore = math.dot(newlySeen.Near - foot.LandingTarget, along) >= leading + margin;
                        bool safeAfter = math.dot(foot.LandingTarget - newlySeen.Far, along) >= trailing + margin;
                        if (foot.TargetFrozen != 0 && (safeBefore || safeAfter))
                        {
                            // Preserve a valid frozen chord: recomputing ordinary stride near touchdown
                            // would teleport a safe preparation step across the newly perceived obstacle.
                            SetObstacleSwingCadence(ref foot, state, body, s, turnOnly);
                            foot.Obstacle = newlySeen;
                            foot.LandingTarget.y = newlySeen.Near.y;
                            foot.LandingNormal = new float3(0, 1, 0);
                            CaptureAnchors(ref foot, input);
                        }
                        else Retarget(ref foot, left, state, body, s, input, yaw, turnOnly);
                    }
                }
                if (foot.TargetFrozen == 0)
                {
                    if (u < s.RetargetUntil || foot.LandingUnsupported != 0)
                    {
                        UpdateLandingShift(ref foot, left, input, left ? body.LeftLeg : body.RightLeg, body, s, state.StairTread);
                        Retarget(ref foot, left, state, body, s, input, yaw, turnOnly);
                    }
                    else foot.TargetFrozen = 1;
                }
                else
                {
                    // A frozen target may still sit with its heel/toe over a riser (the last re-plan landed on
                    // the edge). Supporting the whole sole outranks freezing: nudge the frozen target away from
                    // the riser by the same quarter-sole step, without re-planning anything else.
                    float before = foot.LandingShift, beforeSide = foot.LandingShiftSide;
                    UpdateLandingShift(ref foot, left, input, left ? body.LeftLeg : body.RightLeg, body, s, state.StairTread);
                    if (foot.LandingShift != before || foot.LandingShiftSide != beforeSide)
                    {
                        foot.LandingTarget += math.mul(input.RootRotation,
                            new float3(foot.LandingShiftSide - beforeSide, 0f, foot.LandingShift - before));
                        CaptureAnchors(ref foot, input);
                    }
                    // A nudged (or long-moved) frozen target keeps the height probed at its old spot, which can
                    // belong to another tread. The host probes under the frozen target every frame, so a fresh
                    // hit right under it sets the height.
                    var hit = left ? input.LeftGroundHit : input.RightGroundHit;
                    float tolerance = .005f * body.MinimumLegReach;
                    if (foot.MeasuredLanding == 0 && foot.Obstacle.Valid == 0 && input.TerrainObstacleHit.Valid == 0
                        && hit.Valid != 0 && math.length((hit.Point - foot.LandingTarget).xz) <= tolerance
                        && math.abs(hit.Point.y - foot.LandingTarget.y) > tolerance)
                    {
                        foot.LandingTarget.y = hit.Point.y;
                        foot.LandingNormal = math.normalize(hit.Normal);
                        CaptureAnchors(ref foot, input);
                    }
                }
                foot.LandingTarget = ProtectObstacleLanding(ref foot, foot.LandingTarget, left ? body.LeftLeg : body.RightLeg, body, s, input,
                    input.RootPosition + state.SmoothedVelocity * ((1f - foot.SwingProgress) * foot.SwingSeconds), state.Mode == UHPAGaitMode.Run);
                foot.LandingTarget = StopBeforeObstacle(foot.LandingTarget, left ? body.LeftLeg : body.RightLeg, body, s, input);
                EvaluateSwing(ref foot, left, ref state, body, s, left ? input.LeftSwingProfile : input.RightSwingProfile, left ? body.LeftLeg : body.RightLeg);
                if (pairActive && foot.SwingProgress >= 1f && foot.LandingUnsupported == 0)
                {
                    PlantObstacleFoot(ref foot, ref pairCurve, input); foot.Phase = 0f;
                    float scheduled = math.frac(state.Phase + (left ? 0f : .5f));
                    pairCurve.PairTransfer = ObstacleCompletedClockPhase(foot, pairCurve, scheduled, state.DutyFactor);
                }
            }
            else if (foot.Planted == 0)
            {
                if (foot.LandingUnsupported != 0 && input.HasGroundedSample != 0 && input.Grounded != 0)
                {
                    // Keep the reaching foot airborne, rather than invent support over empty space.
                    // Replanning also permits a host that stops or turns away from the edge to recover.
                    Retarget(ref foot, left, state, body, s, input, yaw, false);
                    EvaluateSwing(ref foot, left, ref state, body, s, left ? input.LeftSwingProfile : input.RightSwingProfile, left ? body.LeftLeg : body.RightLeg);
                }
                else PlantObstacleFoot(ref foot, ref pairCurve, input);
            }
            else if (foot.Pivot == UHPAFootPivot.Ankle
                && math.length(state.SmoothedVelocity) < s.IdleSpeedFraction * math.sqrt(s.Gravity * body.MinimumLegReach))
            {
                // Only while the sole is flat (the material contact is the pivot); during heel or toe
                // rolls the heel/toe is the no-slip point and the foot keeps its heading.
                // Turning on the spot: the stance foot pivots with the body about its fixed contact (pivot
                // turns, ~42% of 180 deg turns in the same study) instead of holding its heading while the
                // trunk turns up to a step's worth over it, which wrung the leg and let the feet cross.
                foot.ContactRotation = math.mul(quaternion.AxisAngle(math.normalizesafe(foot.Normal, new float3(0, 1, 0)), yawDelta),
                    foot.ContactRotation);
                CaptureAnchors(ref foot, input);
            }
        }

        private static void EvaluateSwing(ref UHPAFootGaitState foot, bool left, ref UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPASwingProfile profile, in UHPALimbData limb)
        {
            float u = foot.SwingProgress;
            float height = s.FootLiftFraction * body.MinimumLegReach
                * (s.LiftSpeedBase + (1f - s.LiftSpeedBase) * math.min(1f, state.Froude / s.LiftFroude))
                * (state.Mode == UHPAGaitMode.Run ? s.RunLiftFactor : 1f);
            float blend = GaitMath.SmootherStep(u);
            float lift;
            if (foot.Obstacle.Valid == 0)
            {
                lift = ObstacleLift(foot, profile, limb, body, s, blend, u);
                ref var ordinaryCurve = ref (left ? ref state.LeftObstacleCurve : ref state.RightObstacleCurve);
                ordinaryCurve.PairPlan.Valid = 0; ordinaryCurve.RollCurve.Invalidate();
            }
            else
            {
                float3 along = math.normalizesafe((foot.Obstacle.Far - foot.Obstacle.Near) * new float3(1, 0, 1));
                ObstacleSweepExtents(ref foot, limb, state, body, s, along);
                ref var curve = ref (left ? ref state.LeftObstacleCurve : ref state.RightObstacleCurve);
                bool sameTransfer = curve.RollCurve.IsValid && math.all(curve.PairPlan.Takeoff == foot.LiftoffPoint)
                    && foot.SwingProgress >= curve.PairPlan.Progress;
                float previousSeconds = foot.SwingSeconds;
                if (sameTransfer) foot.SwingSeconds = curve.RollCurve.BaseSeconds;
                CacheObstaclePair(ref curve.PairPlan, ref foot, left, state, body, s);
                float2 path = curve.Evaluate(foot.Obstacle, foot.LiftoffPoint, foot.LandingTarget,
                    foot.ObstacleLeading, foot.ObstacleTrailing, s.ObstacleToeClearanceFraction * body.MinimumLegReach, u, out byte obstaclePrelift);
                foot.ObstaclePrelift = obstaclePrelift;
                int clockRevision = curve.RollCurve.Revision;
                UHPAObstacleRollPlanner.Ensure(ref curve.RollCurve, foot, limb, state, body, s, curve.PairPlan, curve);
                if (curve.RollCurve.IsValid)
                {
                    if (curve.RollCurve.Revision != clockRevision) curve.PairProgress = foot.SwingProgress;
                    foot.SwingSeconds = math.max(foot.SwingSeconds, curve.RollCurve.MinimumSeconds);
                    if (sameTransfer) foot.SwingSeconds = math.max(foot.SwingSeconds, previousSeconds);
                }
                blend = path.x; lift = path.y;
            }
            // Lowering is never faster than a linear descent to zero at touchdown: a re-plan that changes the
            // landing tread mid-swing dropped the foot 0.27 m in a frame. Holding the foot higher for a moment
            // cannot cut into the surface; raising stays immediate (clearance first).
            if (u > foot.HeldLiftProgress && foot.HeldLiftProgress < 1f)
            {
                float allowed = foot.HeldLift * (1f - (u - foot.HeldLiftProgress) / (1f - foot.HeldLiftProgress));
                lift = math.max(lift, allowed);
            }
            foot.HeldLift = lift;
            foot.HeldLiftProgress = u;
            // Landing re-plans (stop limits, late retargets) move the target while the foot is almost there; the
            // swing base then jumped by blend x the change (up to 160 g at the foot when a stop began late in a
            // swing). The horizontal part of each change is kept as an offset that fades out by touchdown
            // (inertialization); the vertical part stays with the clearance rules (raising must be immediate).
            // Not for a terrain host (swing profile present): its obstacle lift is planned for the chord
            // position, and an offset foot cut 0.18 L into a riser.
            if (foot.Obstacle.Valid != 0 || profile.Valid != 0 && !FlatSwingSurface(foot, profile, body)) foot.SwingOffset = float3.zero;
            else if (foot.SwingTracked != 0 && math.any(foot.LandingTarget != foot.LastLandingTarget))
            {
                float3 jump = math.lerp(foot.LiftoffPoint, foot.LastLandingTarget, blend) - math.lerp(foot.LiftoffPoint, foot.LandingTarget, blend);
                jump.y = 0f;
                foot.SwingOffset = foot.SwingOffset * SwingOffsetFade(foot.SwingOffsetBlend, blend) + jump;
                foot.SwingOffsetBlend = blend;
            }
            foot.LastLandingTarget = foot.LandingTarget;
            foot.SwingTracked = 1;
            float3 swingNormal = math.normalizesafe(math.lerp(foot.LiftoffNormal, foot.LandingNormal, blend), foot.LiftoffNormal);
            float baseLift = height * GaitMath.SwingLift(u, s.SwingPeak);
            float extraLift = foot.Obstacle.Valid != 0 ? math.max(0f, lift - baseLift * swingNormal.y) : lift;
            foot.ContactPosition = math.lerp(foot.LiftoffPoint, foot.LandingTarget, blend)
                + swingNormal * baseLift
                + new float3(0f, extraLift, 0f) + foot.SwingOffset * SwingOffsetFade(foot.SwingOffsetBlend, blend);
            foot.LiftoffTreadEnd = LiftoffSurfaceEnd(foot, profile, body, limb, s);
            foot.LandingTreadStart = LandingSurfaceStart(foot, profile, body, limb, s);
            foot.SwingProfileSpacing = profile.SpacingOnChord(foot.LiftoffPoint, foot.LandingTarget);
            foot.ContactRotation = math.slerp(foot.LiftoffRotation, foot.LandingRotation, GaitMath.SmootherStep(u));
            foot.Normal = math.normalizesafe(math.lerp(foot.LiftoffNormal, foot.LandingNormal,
                GaitMath.SmootherStep(u)), foot.LiftoffNormal);
            if (foot.TerrainRejected != 0)
            {
                float2 sampledChord = foot.RejectedFootprint - foot.LiftoffPoint.xz;
                // A rejected end-of-swing foot must not follow a replanned target past the footprint
                // actually queried this frame. That one-frame drift put a toe onto an unseen riser.
                if (math.dot(foot.ContactPosition.xz - foot.RejectedFootprint, sampledChord) > 0f)
                {
                    foot.ContactPosition.x = foot.RejectedFootprint.x;
                    foot.ContactPosition.z = foot.RejectedFootprint.y;
                }
                KeepSoleAboveHeight(ref foot, limb, body, s,
                    foot.RejectionHeight + s.FootholdClearanceFraction * body.MinimumLegReach);
            }
        }

        /// <summary>
        /// Terrain spec §3: extra lift so the whole sole passes over surface rising above the swing chord
        /// (stair nosings, kerbs). The surface excess over the chord is dilated by the sole half-length
        /// (heel and toe lead and trail the contact point along the chord) and interpolated over the
        /// chord parameter; the ordinary swing lift stays on top as the clearance.
        /// </summary>
        // First profile sample off the liftoff surface plane (a slope counts as one plane): until the toe
        // passes it, the sole is still over the surface it left (terrain §2/§3).
        private static float LiftoffSurfaceEnd(in UHPAFootGaitState foot, in UHPASwingProfile profile, in UHPABodyData body,
            in UHPALimbData limb, in UHPAGaitSettings s)
        {
            if (profile.Valid == 0) return 0f;
            float3 n = math.normalizesafe(foot.LiftoffNormal, new float3(0, 1, 0));
            if (n.y < 1e-3f) return 0f;
            float tolerance = .005f * body.MinimumLegReach, boundary = 1f;
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float bj = profile.ParameterOnChord(k, foot.LiftoffPoint, foot.LandingTarget);
                if (bj < 0f || bj > 1f || !SampleNearSwing(foot, profile, k, bj, limb, body, s)) continue;
                float3 delta = math.lerp(foot.LiftoffPoint, foot.LandingTarget, bj) - foot.LiftoffPoint;
                float plane = foot.LiftoffPoint.y - (n.x * delta.x + n.z * delta.z) / n.y;
                if (math.abs(profile.Height(k) - plane) > tolerance) boundary = math.min(boundary, bj);
            }
            return boundary;
        }

        // Mirror of LiftoffSurfaceEnd: the parameter after the last profile sample off the landing surface
        // plane. Beyond it the sole is over the surface it will land on.
        private static float LandingSurfaceStart(in UHPAFootGaitState foot, in UHPASwingProfile profile, in UHPABodyData body,
            in UHPALimbData limb, in UHPAGaitSettings s)
        {
            if (profile.Valid == 0) return 1f;
            float3 n = math.normalizesafe(foot.LandingNormal, new float3(0, 1, 0));
            if (n.y < 1e-3f) return 1f;
            float tolerance = .005f * body.MinimumLegReach, boundary = 0f;
            for (int k = UHPASwingProfile.Samples - 1; k >= 0; k--)
            {
                float bj = profile.ParameterOnChord(k, foot.LiftoffPoint, foot.LandingTarget);
                if (bj < 0f || bj > 1f || !SampleNearSwing(foot, profile, k, bj, limb, body, s)) continue;
                float3 delta = math.lerp(foot.LiftoffPoint, foot.LandingTarget, bj) - foot.LandingTarget;
                float plane = foot.LandingTarget.y - (n.x * delta.x + n.z * delta.z) / n.y;
                if (math.abs(profile.Height(k) - plane) > tolerance) boundary = math.max(boundary, bj);
            }
            return boundary;
        }

        // 1 at the re-plan, 0 at touchdown, flat at both ends (no velocity step when the offset starts or ends).
        private static float SwingOffsetFade(float from, float blend)
            => from >= 1f ? 0f : 1f - GaitMath.SmootherStep((blend - from) / (1f - from));

        private static bool FlatSwingSurface(in UHPAFootGaitState foot, in UHPASwingProfile profile, in UHPABodyData body)
        {
            float tolerance = .005f * body.MinimumLegReach;
            if (math.abs(foot.LandingTarget.y - foot.LiftoffPoint.y) > tolerance) return false;
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
                if (math.abs(profile.Height(k) - foot.LiftoffPoint.y) > tolerance) return false;
            // Flat terrain needs the same replan continuity as a host without obstacle probes. It
            // cannot cut into a riser, so receiving flat samples must not erase the inertial offset.
            return true;
        }

        private static bool SampleNearSwing(in UHPAFootGaitState foot, in UHPASwingProfile profile,
            int sample, float parameter, in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings s)
        {
            if (profile.HasSampleChord == 0) return true;
            float3 sampled = math.lerp(profile.SampleStart, profile.SampleEnd, UHPASwingProfile.Parameter(sample));
            float3 projected = math.lerp(foot.LiftoffPoint, foot.LandingTarget, parameter);
            return math.distance(sampled.xz, projected.xz) <= GaitMath.FootHalfLength(limb, s, body);
        }

        private static float ObstacleLift(in UHPAFootGaitState foot, in UHPASwingProfile profile, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, float blend, float u)
        {
            if (profile.Valid == 0) return 0f;
            // The sole is horizontal: its trailing and leading ends follow the contact by their real offsets
            // (the contact reference need not be mid-sole), measured on the horizontal chord. Walking forward
            // the heel trails and the toe leads; walking backward the heel leads. Below, "heel" is the
            // trailing end and "toe" the leading end.
            float chordLength = math.max(math.length((foot.LandingTarget - foot.LiftoffPoint).xz), 1e-4f);
            // Walking sideways the trailing and leading ends are the sole's edges (SoleExtentAlongChord).
            SoleExtentAlongChord(foot, limb, body, s, out float trailing, out float leading);
            float heel = -trailing;
            float toe = leading;
            float spacing = profile.SpacingOnChord(foot.LiftoffPoint, foot.LandingTarget);
            float lift = 0f;
            // The whole sole travels at the contact's height, so surface under the sole is compared with the
            // chord height at the foot's current chord position, not at the sample.
            float chordHere = math.lerp(foot.LiftoffPoint.y, foot.LandingTarget.y, blend);
            // Edges: a raised sample only bounds its riser to within one spacing. Two exact facts narrow it:
            // the liftoff toe and the landing heel stand on their own treads (landings are moved off risers
            // by the sole probes, terrain §2). So a riser behind the foot lies before the landing heel spot,
            // and one ahead lies beyond the liftoff toe spot.
            // Ahead, the toe reaches full height by the earliest possible riser position, approaching it no
            // steeper than 45 deg (the rise spread over a horizontal distance equal to its height). Behind,
            // the heel holds full height until the latest possible riser position and descends over the same
            // 45 deg distance, ending by touchdown. Switching the lift within 0.005 L of travel, as before,
            // jerked the foot (up to 450 g at 60 Hz on stairs).
            float minimum = .005f * body.MinimumLegReach / chordLength;
            float epsilon = .005f * body.MinimumLegReach;
            // The liftoff and landing treads are known samples too (parameters 0 and 1): walking down, the
            // heel can still be over the liftoff tread behind the first profile sample; walking up, the toe
            // reaches the landing tread before the last one.
            for (int j = -1; j <= UHPASwingProfile.Samples; j++)
            {
                float bj = j < 0 ? 0f : j == UHPASwingProfile.Samples ? 1f
                    : profile.ParameterOnChord(j, foot.LiftoffPoint, foot.LandingTarget);
                // Keep the queried obstacle in world space after a stair/stop replan. Compressing a
                // long sampled chord onto a short new step teleported distant risers under the toe.
                if (j >= 0 && j < UHPASwingProfile.Samples && profile.HasSampleChord != 0)
                {
                    if (bj - spacing > 1f + leading || bj + spacing < trailing) continue;
                    if (!SampleNearSwing(foot, profile, j, bj, limb, body, s)) continue;
                }
                float height = j < 0 ? foot.LiftoffPoint.y : j == UHPASwingProfile.Samples ? foot.LandingTarget.y : profile.Height(j);
                // Terrain §3: higher than the step-over height is a wall, not something to lift the foot over.
                if (StepExceedsHeightLimit(height, math.max(foot.StepOverBase, foot.LiftoffPoint.y), body.MinimumLegReach, s)) continue;
                float excess = height - chordHere;
                if (excess <= 0f) continue;
                float weight;
                if (bj <= blend)
                {
                    // Ramp lengths come from fixed heights (above the landing tread behind, above the liftoff
                    // tread ahead): sized from the current excess, which shrinks as the chord climbs, the
                    // window ran ahead of the toe and the lift dropped 14 cm in a frame.
                    float ramp = math.max(0f, height - foot.LandingTarget.y) / chordLength;
                    float edge = math.min(bj + spacing, 1f - heel);
                    float end = math.min(edge + ramp, 1f - heel);
                    float begin = math.min(edge, end - minimum);
                    weight = 1f - GaitMath.SmootherStep(((blend - heel) - begin) / math.max(end - begin, 1e-6f));
                }
                else
                {
                    float ramp = math.max(0f, height - foot.LiftoffPoint.y) / chordLength;
                    float edge = math.max(bj - spacing, toe);
                    float begin = math.max(edge - ramp, toe);
                    float end = math.max(edge, begin + minimum);
                    weight = GaitMath.SmootherStep(((blend + toe) - begin) / math.max(end - begin, 1e-6f));
                    // A true obstacle (above the straight liftoff-to-landing chord, unlike an even slope) is
                    // also cleared in time: the foot lifts over it by the normal swing peak (SwingPeak), as
                    // people lift the foot first when climbing stairs. Horizontal progress barely moves early
                    // in the swing, so the spatial window alone raised the foot 0.25 m within one frame.
                    if (height - math.lerp(foot.LiftoffPoint.y, foot.LandingTarget.y, bj) > epsilon)
                        weight = math.max(weight, GaitMath.SmootherStep(u / math.max(s.SwingPeak, 1e-3f)));
                }
                lift = math.max(lift, excess * weight);
            }
            return lift;
        }

        private static void Plant(ref UHPAFootGaitState foot, in UHPAGaitInput input)
        {
            foot.Planted = 1;
            foot.RecoveringSupport = 0;
            foot.SwingProgress = 1f;
            foot.ContactPosition = foot.LandingTarget;
            foot.ContactRotation = foot.LandingRotation;
            foot.Normal = foot.LandingNormal;
            foot.StepCount++;
            foot.LastPlantPosition = foot.ContactPosition;
            if (foot.SettleStepsRemaining > 0) foot.SettleStepsRemaining--;
            CaptureAnchors(ref foot, input);
        }

        // spec §11: finish active swings, blend flight to double support, then gather feet sequentially.
        private static void StopStep(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            if (state.Transition == UHPAGaitTransition.Rest || state.Transition == UHPAGaitTransition.Returning)
                return;
            if (state.Transition != UHPAGaitTransition.Stopping && state.Transition != UHPAGaitTransition.Settling)
            {
                state.Transition = UHPAGaitTransition.Stopping;
                state.LeftObstacleCurve.PairTransfer = state.RightObstacleCurve.PairTransfer = 0;
                state.LeftFoot.SettleStepsRemaining = state.RightFoot.SettleStepsRemaining = 0;
                // A swing aimed at where a turning body would face at touchdown overshoots once the turn
                // stops (~40 deg at 144 deg/s) and then needs an extra settle step: re-aim it at the neutral
                // stance of the body as it now stands (yaw rate 0 means no turn prediction).
                if (math.length(state.SmoothedVelocity) < s.IdleSpeedFraction * math.sqrt(s.Gravity * body.MinimumLegReach))
                {
                    if (state.LeftFoot.Planted == 0) Retarget(ref state.LeftFoot, true, state, body, s, input, 0f, true);
                    if (state.RightFoot.Planted == 0) Retarget(ref state.RightFoot, false, state, body, s, input, 0f, true);
                }
                LimitStoppingLanding(ref state.LeftFoot, body.LeftLeg, body, s, input, state.Mode == UHPAGaitMode.Run);
                LimitStoppingLanding(ref state.RightFoot, body.RightLeg, body, s, input, state.Mode == UHPAGaitMode.Run);
            }
            if (state.Transition == UHPAGaitTransition.Stopping)
            {
                state.Phase = math.frac(state.Phase + math.max(s.WalkFrequencyMin, state.Frequency) * input.DeltaTime);
                FinishSwing(ref state.LeftFoot, true, ref state, body, s, input);
                FinishSwing(ref state.RightFoot, false, ref state, body, s, input);
                bool doubleSupport = state.Phase < state.DutyFactor && math.frac(state.Phase + .5f) < state.DutyFactor;
                if (state.LeftFoot.Planted == 0 || state.RightFoot.Planted == 0 || !doubleSupport) return;
                state.Transition = UHPAGaitTransition.Settling;
                SettleBudget(ref state.LeftFoot, body.LeftLeg, body, s, input, true);
                SettleBudget(ref state.RightFoot, body.RightLeg, body, s, input, false);
            }
            if (state.LeftFoot.Planted == 0 || state.LeftFoot.SettleStepsRemaining > 0)
                SettleFoot(ref state.LeftFoot, true, ref state, body, s, input);
            else if (state.RightFoot.Planted == 0 || state.RightFoot.SettleStepsRemaining > 0)
                SettleFoot(ref state.RightFoot, false, ref state, body, s, input);
            else
            {
                state.Transition = UHPAGaitTransition.Returning;
                state.TransitionSeconds = 0f;
                state.ReturnPelvisOffset = state.PelvisOffsetInRoot;
                state.ReturnPelvisRotation = state.PelvisRotation;
                state.ReturnLean = state.TorsoLeanRadians;
            }
        }

        private static void SettleBudget(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, bool left)
        {
            float error = math.distance(foot.ContactPosition, Neutral(limb, body, s, input, left, out _));
            foot.SettleStepsRemaining = (byte)(error <= s.SettleFraction * body.MinimumLegReach ? 0
                : error > s.TwoSettleStepsFraction * body.MinimumLegReach ? 2 : 1);
        }

        private static void SettleFoot(ref UHPAFootGaitState foot, bool left, ref UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            if (left) state.LeftObstacleCurve.PairTransfer = 0; else state.RightObstacleCurve.PairTransfer = 0;
            if (foot.Planted != 0)
            {
                if (left) state.LeftObstacleCurve.PreparationReady = 0; else state.RightObstacleCurve.PreparationReady = 0;
                BeginSwing(ref foot, left, state, body, s, input, 0f, true);
            }
            FinishSwing(ref foot, left, ref state, body, s, input);
        }

        private static void FinishSwing(ref UHPAFootGaitState foot, bool left, ref UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            if (foot.Planted != 0) return;
            if (left) state.LeftObstacleCurve.PairTransfer = 0; else state.RightObstacleCurve.PairTransfer = 0;
            ref var finishingCurve = ref (left ? ref state.LeftObstacleCurve : ref state.RightObstacleCurve);
            ApplyMeasuredFoothold(ref foot, left, state, body, s, input);
            if (foot.LandingUnsupported != 0 || UnsupportedLanding(foot, left, foot.LandingTarget, state, body, s, input))
            {
                foot.LandingUnsupported = 1;
                foot.TargetFrozen = 0;
                Retarget(ref foot, left, state, body, s, input, 0f, true);
                // A late stop can leave the reaching foot at the end of its unsupported swing. Once a
                // fresh neutral support is found, gather from that current position as a new free-foot
                // transfer instead of snapping an already-complete swing onto the changed target.
                if (foot.LandingUnsupported == 0)
                {
                    finishingCurve.PreparationReady = 0;
                    BeginSwing(ref foot, left, state, body, s, input, 0f, true);
                }
            }
            AdvanceObstacleClock(ref foot, ref finishingCurve, input.DeltaTime);
            foot.TargetFrozen = (byte)(foot.LandingUnsupported == 0 ? 1 : 0);
            EvaluateSwing(ref foot, left, ref state, body, s, left ? input.LeftSwingProfile : input.RightSwingProfile, left ? body.LeftLeg : body.RightLeg);
            if (foot.SwingProgress >= 1f && foot.LandingUnsupported == 0)
                PlantObstacleFoot(ref foot, ref finishingCurve, input);
        }

        private static float HeadingError(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPAGaitInput input)
        {
            quaternion heading = math.mul(foot.ContactRotation, math.inverse(limb.EndRotationInRoot));
            return math.abs(GaitMath.SignedYaw(heading, input.RootRotation, input.GroundNormal));
        }

        private static void BeginReset(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput previous)
        {
            CaptureLiftoffCorrection(ref state.LeftFoot, body.LeftLeg, body, s);
            CaptureLiftoffCorrection(ref state.RightFoot, body.RightLeg, body, s);
            state.ResetCount++;
            state.Phase = 0f;
            state.Transition = UHPAGaitTransition.Resetting;
            state.TransitionSeconds = 0f;
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = float3.zero;
            state.LeftFoot.LiftoffPoint = state.LeftFoot.ContactPosition;
            state.RightFoot.LiftoffPoint = state.RightFoot.ContactPosition;
            CaptureAnchors(ref state.LeftFoot, previous);
            CaptureAnchors(ref state.RightFoot, previous);
        }

        private static void ResetStep(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            state.TransitionSeconds += input.DeltaTime;
            float u = math.saturate(state.TransitionSeconds / s.SoftResetSeconds);
            ResetFoot(ref state.LeftFoot, body.LeftLeg, body, s, input, true, u);
            ResetFoot(ref state.RightFoot, body.RightLeg, body, s, input, false, u);
            if (u >= 1f)
            {
                state.Transition = UHPAGaitTransition.Rest;
                state.Phase = 0f;
            }
        }

        private static void ResetFoot(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, bool left, float u)
        {
            foot.Planted = (byte)(u >= 1f ? 1 : 0);
            foot.SwingProgress = u;
            foot.SettleStepsRemaining = 0;
            foot.ContactPosition = math.lerp(foot.LiftoffPoint, Neutral(limb, body, s, input, left, out var normal),
                GaitMath.SmootherStep(u));
            foot.Normal = normal;
            foot.ContactRotation = GaitMath.FootRotation(input.RootRotation, limb, normal, s);
            foot.LandingTarget = foot.ContactPosition;
            foot.LandingRotation = foot.ContactRotation;
            foot.LandingNormal = normal;
            CaptureAnchors(ref foot, input);
        }

        // spec §12: same local material-point semantics as Contacts.SupportAnchor, without managed references.
        private static void CaptureAnchors(ref UHPAFootGaitState foot, in UHPAGaitInput input)
        {
            foot.SupportId = input.SupportId;
            foot.SupportRevision = input.SupportRevision;
            quaternion inverse = math.inverse(input.SupportRotation);
            foot.AnchorLocalPosition = math.mul(inverse, foot.ContactPosition - input.SupportPosition);
            foot.LastPlantLocalPosition = math.mul(inverse, foot.LastPlantPosition - input.SupportPosition);
            foot.LiftoffLocalAnkleCorrection = math.mul(inverse, foot.LiftoffAnkleCorrection);
            foot.AnchorLocalRotation = math.mul(inverse, foot.ContactRotation);
            foot.AnchorLocalNormal = math.mul(inverse, foot.Normal);
            foot.LiftoffLocalPosition = math.mul(inverse, foot.LiftoffPoint - input.SupportPosition);
            foot.LandingLocalPosition = math.mul(inverse, foot.LandingTarget - input.SupportPosition);
            foot.LiftoffLocalRotation = math.mul(inverse, foot.LiftoffRotation);
            foot.LandingLocalRotation = math.mul(inverse, foot.LandingRotation);
            foot.LiftoffLocalNormal = math.mul(inverse, foot.LiftoffNormal);
            foot.LandingLocalNormal = math.mul(inverse, foot.LandingNormal);
        }

        private static void TransportFoot(ref UHPAFootGaitState foot, in UHPAGaitInput input)
        {
            // A new support identity is explicitly rebound without transporting the old material point.
            if (foot.SupportId != input.SupportId || foot.SupportRevision != input.SupportRevision)
                CaptureAnchors(ref foot, input);
            if (foot.SupportId == 0) return;
            foot.ContactPosition = input.SupportPosition + math.mul(input.SupportRotation, foot.AnchorLocalPosition);
            foot.LastPlantPosition = input.SupportPosition + math.mul(input.SupportRotation, foot.LastPlantLocalPosition);
            foot.LiftoffAnkleCorrection = math.mul(input.SupportRotation, foot.LiftoffLocalAnkleCorrection);
            foot.ContactRotation = math.mul(input.SupportRotation, foot.AnchorLocalRotation);
            foot.Normal = math.mul(input.SupportRotation, foot.AnchorLocalNormal);
            foot.LiftoffPoint = input.SupportPosition + math.mul(input.SupportRotation, foot.LiftoffLocalPosition);
            foot.LandingTarget = input.SupportPosition + math.mul(input.SupportRotation, foot.LandingLocalPosition);
            foot.LiftoffRotation = math.mul(input.SupportRotation, foot.LiftoffLocalRotation);
            foot.LandingRotation = math.mul(input.SupportRotation, foot.LandingLocalRotation);
            foot.LiftoffNormal = math.mul(input.SupportRotation, foot.LiftoffLocalNormal);
            foot.LandingNormal = math.mul(input.SupportRotation, foot.LandingLocalNormal);
        }
    }
}
