using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    /// <summary>Allocation-free gait kernel. Captured settings/body are immutable job inputs.
    /// Step samples input at frame end and interpolates from the last accepted sample.
    /// Small deterministic integration intervals also resolve contacts crossed inside a frame.</summary>
    public static partial class GaitCycle
    {
        private const float IntegrationHz = 240f;

        public static void Initialize(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            state = default;
            var safe = input;
            if (!ValidInput(input))
            {
                safe = new UHPAGaitInput
                {
                    RootRotation = quaternion.identity,
                    GroundNormal = new float3(0, 1, 0),
                    SupportRotation = quaternion.identity,
                    SupportDeltaRotation = quaternion.identity
                };
                state.NonFiniteInputCount = 1;
            }
            Normalize(ref safe);
            state.Initialized = 1;
            state.Mode = UHPAGaitMode.Idle;
            state.Transition = UHPAGaitTransition.Rest;
            state.DutyFactor = settings.WalkDutySlow;
            state.Stride = math.max(body.MinimumLegReach, 1e-4f) * settings.WalkStrideMinFraction;
            state.Frequency = settings.WalkFrequencyMin;
            state.PelvisOffsetInRoot = new float3(0, -settings.PelvisRestLowerFraction * body.MinimumLegReach, 0);
            state.PelvisRotation = quaternion.identity;
            state.PreviousRootPosition = safe.RootPosition;
            state.PreviousRootRotation = safe.RootRotation;
            state.PreviousInput = safe;
            InitializeFoot(ref state.LeftFoot, body.LeftLeg, body, settings, safe, true);
            InitializeFoot(ref state.RightFoot, body.RightLeg, body, settings, safe, false);
            state.PelvisOffsetInRoot.y += SupportHeight(body, state, safe);
            BuildOutput(default(UHPAMantlePlan), ref state, body, settings, safe, out state.LastOutput);
        }

        public static void Step(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, out UHPAGaitOutput output)
            => Step(ref state, body, settings, input, out output, false);

        /// <summary>Hosts that warm the native traversal planner can opt into its cached searches. The mantle plan is
        /// not part of <see cref="UHPAGaitState"/> (two copies of it put the state past Mono's 10,000 byte by-value
        /// limit); without a hold it lives only for this call, so a mantle blend-out after the command goes inactive
        /// needs the overload that takes a hold.</summary>
        public static void Step(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, out UHPAGaitOutput output, bool nativeTraversal)
        {
            var none = default(UHPAMantlePlan);
            Step(ref state, body, settings, input, ref none, out output, nativeTraversal);
        }

        /// <summary>Steps with a host-owned mantle hold: the plan the state is mantling or blending out of. The gait
        /// copies the command's plan into it while a mantle is active and reads it back for the blend-out after the
        /// command goes inactive. Keep one hold per state and pass it every frame (it may live in a job struct).</summary>
        public static void Step(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, ref UHPAMantlePlan held,
            out UHPAGaitOutput output, bool nativeTraversal)
        {
            if (state.Initialized == 0)
            {
                Initialize(ref state, body, settings, input);
                if (!ValidInput(input))
                {
                    output = state.LastOutput;
                    return;
                }
            }
            output = state.LastOutput;
            if (!ValidInput(input))
            {
                state.NonFiniteInputCount++;
                return; // spec foundation: preserve the *entire* last output on rejection.
            }
            if (input.DeltaTime == 0f) return;
            var acceptedState = state;
            // The mantle hold is not part of the state: keep what a rejected frame must restore (only mantle frames change it).
            bool planAtRisk = input.Mantle.Active != 0 && input.Mantle.Plan.Valid != 0;
            UHPAMantlePlan acceptedPlan = planAtRisk ? held : default;
            var current = input;
            Normalize(ref current);
            var before = state.PreviousInput;
            state.TerrainFeedback = ObstacleFeedback(current, body, settings);
            state.TerrainFeedback = TerrainFoothold.Feedback(state.TerrainFeedback, current);
            // Terrain §6b: while mantling the cycle is frozen and the mantle pose replaces it.
            bool mantling = MantleAdvance(ref held, ref state, body, settings, current);
            // The vault (docs/uhpa/specs/vault.md) freezes the cycle the same way while it poses the body.
            mantling |= VaultAdvance(ref state, body, settings, current);
            float3 carriedRoot = CarryPoint(state.PreviousRootPosition, current);
            float distance = math.length(GaitMath.Planar(current.RootPosition - carriedRoot, current.GroundNormal));
            float jump = math.distance(current.RootPosition, carriedRoot);
            quaternion carriedRotation = CarryRotation(state.PreviousRootRotation, current);
            float turn = math.abs(GaitMath.SignedYaw(carriedRotation, current.RootRotation, current.GroundNormal));
            float advance = GaitMath.PhaseAdvance(distance, turn, body, state.Stride);
            // In flight the controller moves the root freely, and while mantling the mantle drives it: the
            // feet are not planted to be dragged.
            if (state.Jump.Phase != UHPAJumpPhase.Air && !mantling
                && (jump > settings.RootJumpFraction * body.MinimumLegReach || advance > settings.PhaseAdvanceMax))
                BeginReset(ref state, body, settings, before);

            // 30/60/120 Hz share 240 Hz integration points; interpolation avoids frame-sized event errors.
            int intervals = mantling ? 0 : math.max(1, (int)math.ceil(current.DeltaTime * IntegrationHz - 1e-4f));
            float dt = current.DeltaTime / intervals;
            for (int i = 1; i <= intervals; i++)
            {
                var sample = Interpolate(before, current, (float)(i - 1) / intervals, (float)i / intervals);
                sample.DeltaTime = dt;
                if (i > 1)
                {
                    // Landing sole probes answer one question per host frame: each may shift a landing once.
                    // Re-applied on every 240 Hz sub-step, one stale probe walked a landing metres down a
                    // flight (Watcher: -3.5 m over 6 steps) before the host could probe the new spot.
                    sample.LeftHeelHit.Valid = sample.LeftToeHit.Valid = 0;
                    sample.RightHeelHit.Valid = sample.RightToeHit.Valid = 0;
                    sample.LeftInnerHit.Valid = sample.LeftOuterHit.Valid = 0;
                    sample.RightInnerHit.Valid = sample.RightOuterHit.Valid = 0;
                }
                // Swing profiles were probed along the chords of the previous host update: only the first
                // sub-step still has those chords (later ones re-plan the landing), so only it measures stairs.
                state.FreshProbes = (byte)(i == 1 ? 1 : 0);
                Integrate(ref state, body, settings, sample);
                CrawlCycle.Integrate(ref state.Crawl, body, settings, sample);
            }
            WallAvoidance.AdvanceBrace(ref state.WallBrace, before, current, body, settings,
                mantling || state.Crawl.Blend > 0f || state.Jump.Phase != UHPAJumpPhase.None);
            CollectObstacleFeedback(ref state, body, settings);
            state.PreviousInput = current;
            BuildOutput(held, ref state, body, settings, current, out output);
            float recoil = math.radians(settings.WallBraceLeanDegrees) * state.WallBrace.Weight;
            output.TorsoLeanRadians -= recoil;
            output.HeadRotation = math.mul(math.inverse(math.mul(math.mul(
                quaternion.RotateY(output.TorsoCounterYawRadians), quaternion.RotateX(output.TorsoLeanRadians)),
                output.PelvisRotation)), quaternion.RotateX(state.HeadPitchRadians));
            ApplyJump(ref state, body, settings, current, ref output);
            CrawlCycle.Apply(ref state.Crawl, body, settings, current, ref output);
            MantleApply(held, ref state, body, settings, current, ref output);
            VaultApply(ref state, body, settings, current, ref output, nativeTraversal);
            if (!FiniteOutput(output) || !GaitMath.Finite(state.SmoothedVelocity)
                || !math.isfinite(state.Froude))
            {
                state = acceptedState;
                if (planAtRisk) held = acceptedPlan;
                state.NonFiniteInputCount++;
                output = state.LastOutput;
                return;
            }
            CaptureJumpFootVelocity(ref state, current, output);
            state.LastOutput = output;
        }

        private static void Integrate(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            float dt = input.DeltaTime;
            TransportFoot(ref state.LeftFoot, input);
            TransportFoot(ref state.RightFoot, input);
            float3 rootBefore = CarryPoint(state.PreviousRootPosition, input);
            quaternion rotationBefore = CarryRotation(state.PreviousRootRotation, input);
            float3 motion = GaitMath.Planar(input.RootPosition - rootBefore, input.GroundNormal);
            float yawDelta = GaitMath.SignedYaw(rotationBefore, input.RootRotation, input.GroundNormal);
            float yawRate = input.YawRate - (input.HasSupportTransport != 0 ? input.SupportYawRate : 0f);
            float3 velocity = GaitMath.Planar(input.ActualVelocity
                - (input.HasSupportTransport != 0 ? input.SupportVelocity : float3.zero), input.GroundNormal);
            state.PreviousSmoothedVelocity = CarryVector(state.SmoothedVelocity, input);
            state.SmoothedVelocity = math.lerp(state.PreviousSmoothedVelocity, velocity,
                GaitMath.Response(dt, s.SpeedResponseSeconds)); // spec §1
            float speed = math.length(state.SmoothedVelocity);
            float length = math.max(body.MinimumLegReach, 1e-4f);
            state.Froude = speed * speed / (s.Gravity * length);
            UpdateJump(ref state, body, s, input);
            if (state.Jump.Phase == UHPAJumpPhase.Air)
            {
                // Flight: the cycle waits (the feet are drawn by the jump layer); the pelvis returns to its
                // rest height under the root.
                float3 rest = new float3(0, -s.PelvisRestLowerFraction * length, 0);
                state.PelvisOffsetInRoot = math.lerp(state.PelvisOffsetInRoot, rest, GaitMath.Response(dt, s.LeanResponseSeconds));
                state.PelvisVelocity = float3.zero;
                state.PreviousRootPosition = input.RootPosition;
                state.PreviousRootRotation = input.RootRotation;
                return;
            }
            bool obstacleTransfer = ObstacleTransferActive(state, body, s);
            bool idle = !obstacleTransfer && speed < s.IdleSpeedFraction * math.sqrt(s.Gravity * length)
                && math.abs(yawRate) < s.IdleYawRate;
            bool running = input.Running != 0 || (state.Mode == UHPAGaitMode.Run
                ? state.Froude >= s.RunExitFroude : state.Froude > s.RunEnterFroude);
            running &= !DownhillGait.RestrictsRunning(ref state.DownhillRunLimited, velocity, input.GroundNormal, s);
            state.Mode = idle ? UHPAGaitMode.Idle : running ? UHPAGaitMode.Run : UHPAGaitMode.Walk;
            float response = GaitMath.Response(dt, s.GaitResponseSeconds);
            state.DutyFactor = math.lerp(state.DutyFactor, GaitMath.Duty(state.Froude, running && !idle, s), response);
            float3 localVelocity = math.mul(math.inverse(input.RootRotation), state.SmoothedVelocity);
            GaitMath.StrideAndFrequency(speed, state.Froude, length, running, localVelocity, s,
                out float stride, out float frequency);
            float previousStride = state.Stride;
            state.Stride = math.lerp(state.Stride, stride, response);
            // Turning on the spot steps at |yaw rate| / (2 TurnStepRadians) cycles per second; without it
            // the swing time came from the zero walking speed (slowest cadence, 0.58 s instead of 0.35 s),
            // so the swing still open when a turn ended and the settle steps dragged on.
            frequency = math.max(frequency, math.abs(yawRate) * .5f / GaitMath.TurnStepRadians);
            state.Frequency = math.lerp(state.Frequency, frequency, response);
            float reachableStride = GaitMath.MaximumReachableStride(body, s, state.DutyFactor, state.Froude);
            if (state.Stride > reachableStride)
            {
                state.Stride = reachableStride;
                state.Frequency = math.max(state.Frequency, speed / reachableStride);
            }
            // Terrain §5: one tread per step on stairs. The stride (two steps) is capped at two treads, so
            // at the controller's speed the cadence rises instead of feet skipping steps and swinging
            // through the nosings in between.
            // An isolated bump is not a flight: interpreting its front/back as two stair edges
            // collapsed the cadence to a tiny tread and popped a curb swing upward in one frame.
            bool leftObstacle = input.LeftObstacle.Valid != 0 || state.LeftFoot.Obstacle.Valid != 0;
            bool rightObstacle = input.RightObstacle.Valid != 0 || state.RightFoot.Obstacle.Valid != 0;
            DetectStairs(ref state, leftObstacle ? default : input.LeftSwingProfile, input.LeftGroundHit, state.LeftFoot, s, body, dt);
            DetectStairs(ref state, rightObstacle ? default : input.RightSwingProfile, input.RightGroundHit, state.RightFoot, s, body, 0f);
            // Walking sideways on stairs is step-to (see GaitFootPlanning.OnTread): each foot moves one tread
            // per cycle, so the cycle covers one tread, not two.
            float3 stairTravel = state.SmoothedVelocity * new float3(1, 0, 1);
            float3 stairFacing = math.mul(input.RootRotation, new float3(0, 0, 1)) * new float3(1, 0, 1);
            bool stairSideways = math.lengthsq(stairTravel) > 1e-6f && math.lengthsq(stairFacing) > 1e-6f
                && math.abs(math.dot(math.normalize(stairTravel), math.normalize(stairFacing))) < math.SQRT2 * .5f;
            // Treads are horizontal, while the phase advances by the root's travel in the ground plane
            // (GaitMath.PhaseAdvance), which on the ramp through the nosings is longer by the ratio of the
            // velocity in that plane to its horizontal part. Capped at two horizontal treads, each cycle
            // carried the body 2 cos(pitch) treads (0.75 of the feet's two treads on 0.4 L risers) and the feet
            // drew ahead of it, by 0.45 m at the top of the flight walking backward (ankle 46.6 deg).
            float horizontalSpeed = math.length(stairTravel);
            float planar = horizontalSpeed > 1e-4f ? math.max(1f, speed / horizontalSpeed) : 1f;
            float stairStride = (stairSideways || HighStairStepTo(state.StairRise, length, s) ? 1f : 2f) * state.StairTread * planar;
            if (state.StairTread > 0f && state.Stride > stairStride)
            {
                state.Stride = stairStride;
                state.Frequency = math.max(state.Frequency, speed / state.Stride);
            }
            // Deadbeat catch-up: when the planned tread lies ahead of the phase-planned landing, one cycle
            // with the stride longer by that lead brings the body level with its feet (the feet still step
            // one tread at a time, the body covers the lead in the slower cycle). No gain to tune.
            // The stride stays at least half the stair stride (the cadence at most doubles) when the body is
            // ahead of its feet instead (lead < 0).
            float lead = state.LeftFoot.Planted == 0 ? state.LeftFoot.StairLead : state.RightFoot.Planted == 0 ? state.RightFoot.StairLead : 0f;
            float swingSpacing = state.LeftFoot.Planted == 0 ? state.LeftFoot.StepToSpacing : state.RightFoot.StepToSpacing;
            if (state.StairTread > 0f && stairSideways && swingSpacing == 0f)
            {
                // A narrow tread holds one sole. Lead is a held geometric error, not a displacement
                // every integration tick: filter the desired stride once, including grid acquisition.
                float targetStride = math.max(math.min(math.min(stride, reachableStride), stairStride)
                    + lead * planar, .5f * stairStride);
                state.Stride = math.lerp(previousStride, targetStride, response);
                state.Frequency = speed / state.Stride;
            }
            else if (state.StairTread > 0f && lead != 0f)
            {
                state.Stride = math.max(state.Stride + lead * planar, .5f * stairStride);
                state.Frequency = speed / state.Stride;
            }

            if (state.Transition == UHPAGaitTransition.Resetting)
            {
                ResetStep(ref state, body, s, input);
            }
            else if (!idle)
            {
                bool translating = obstacleTransfer || speed >= s.IdleSpeedFraction * math.sqrt(s.Gravity * length);
                // Step once the stance feet would lag the body by more than TurnStepDegrees at touchdown:
                // current heading error plus the yaw accumulated over one swing at the slowest walking
                // cadence. Slow heading adjustments still wait for the threshold; a fast turn starts at
                // once instead of after 25 deg of leg wringing.
                float swingAhead = math.abs(yawRate) * (1f - state.DutyFactor) / math.max(s.WalkFrequencyMin, 1e-3f);
                bool turnReady = HeadingError(state.LeftFoot, body.LeftLeg, input) + swingAhead > math.radians(s.TurnStepDegrees)
                    || HeadingError(state.RightFoot, body.RightLeg, input) + swingAhead > math.radians(s.TurnStepDegrees);
                if (translating || turnReady)
                {
                    if (state.Transition == UHPAGaitTransition.Rest || state.Transition == UHPAGaitTransition.Returning)
                        Start(ref state, body);
                    else if (state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling)
                    {
                        // Resuming an unfinished stop changes cadence, not the existing cycle phase - unless a
                        // settle step is in the air, whose own progress then defines the phase.
                        ContinueOpenSwing(ref state);
                        state.Transition = UHPAGaitTransition.Moving;
                        state.LeftFoot.SettleStepsRemaining = state.RightFoot.SettleStepsRemaining = 0;
                    }
                }
                else if (state.Transition == UHPAGaitTransition.Stopping || state.Transition == UHPAGaitTransition.Settling)
                    StopStep(ref state, body, s, input);
                if (state.Transition == UHPAGaitTransition.Starting || state.Transition == UHPAGaitTransition.Moving)
                {
                    float phaseAdvance = obstacleTransfer ? ObstaclePhaseAdvance(state, s, dt)
                        : GaitMath.PhaseAdvance(math.length(motion), math.abs(yawDelta), body, state.Stride);
                    state.Phase = math.frac(state.Phase + phaseAdvance);
                    CycleFoot(ref state.LeftFoot, true, ref state, body, s, input, yawRate, yawDelta);
                    CycleFoot(ref state.RightFoot, false, ref state, body, s, input, yawRate, yawDelta);
                    state.Transition = UHPAGaitTransition.Moving;
                }
            }
            else
            {
                StopStep(ref state, body, s, input);
            }
            // Predict paired hips before bounding the ankle. The prior frame's higher airborne
            // hips can falsely reject a valid heel strike and lower the support at contact.
            float3 previousPelvis = state.PelvisOffsetInRoot;
            quaternion previousPelvisRotation = state.PelvisRotation;
            var predictedPelvis = previousPelvis; var predictedPelvisRotation = previousPelvisRotation;
            bool pairedPose = ObstaclePairPelvis(ref predictedPelvis, ref predictedPelvisRotation, state, body, s, dt, input.RootPosition);
            if (pairedPose) { state.PelvisOffsetInRoot = predictedPelvis; state.PelvisRotation = predictedPelvisRotation; }
            UpdateRoll(ref state.LeftFoot, body.LeftLeg, state, body, s, input, dt);
            UpdateRoll(ref state.RightFoot, body.RightLeg, state, body, s, input, dt);
            if (pairedPose) { state.PelvisOffsetInRoot = previousPelvis; state.PelvisRotation = previousPelvisRotation; }
            UpdateBody(ref state, body, s, input);
            ConstrainObstacleAnkle(ref state.LeftFoot, body.LeftLeg, state, body, s, input);
            ConstrainObstacleAnkle(ref state.RightFoot, body.RightLeg, state, body, s, input);
            state.PreviousRootPosition = input.RootPosition;
            state.PreviousRootRotation = input.RootRotation;
        }

        // spec §11: start with the trailing foot; a tie belongs to the left foot.
        private static void Start(ref UHPAGaitState state, in UHPABodyData body)
        {
            float3 direction = math.normalizesafe(state.SmoothedVelocity);
            bool left = math.dot(state.LeftFoot.ContactPosition - state.RightFoot.ContactPosition, direction)
                <= 1e-5f * body.MinimumLegReach;
            state.Phase = math.frac(state.DutyFactor + (left ? 0f : .5f));
            ContinueOpenSwing(ref state);
            state.Transition = UHPAGaitTransition.Starting;
            state.LeftFoot.SettleStepsRemaining = state.RightFoot.SettleStepsRemaining = 0;
        }

        // A foot still in the air when the cycle (re)starts keeps its swing: the phase continues that swing
        // from its progress. Otherwise its phase could fall into stance and plant it at once (swing progress
        // 0.06 -> 1 in a frame when a turn or walk started during a settle step: 48-130 g at the foot).
        private static void ContinueOpenSwing(ref UHPAGaitState state)
        {
            bool left = state.LeftFoot.Planted == 0;
            if (!left && state.RightFoot.Planted != 0) return;
            float u = math.saturate(left ? state.LeftFoot.SwingProgress : state.RightFoot.SwingProgress);
            state.Phase = math.frac(state.DutyFactor + u * (1f - state.DutyFactor) - (left ? 0f : .5f));
        }

        private static void UpdateRoll(ref UHPAFootGaitState foot, in UHPALimbData limb, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float dt)
        {
            float previousRoll = foot.RollRadians;
            bool cachedObstacleRoll = false;
            bool running = state.Mode == UHPAGaitMode.Run;
            float backward = GaitMath.BackwardWeight(state.SmoothedVelocity, input.RootRotation, input.GroundNormal);
            float target = GaitMath.Roll(foot.Phase, state.DutyFactor, foot.Planted != 0,
                foot.SwingProgress, running, backward, s, out var pivot);
            if (foot.Planted != 0) target = math.min(target, ObstacleSupportToeOff(foot, limb, state, body, s, input));
            if (foot.Planted == 0 && foot.Obstacle.Valid != 0)
            {
                float envelope = GaitMath.SwingLift(foot.SwingProgress, s.SwingPeak);
                target = math.lerp(target, math.radians(s.ObstacleToeUpDegrees), envelope);
                if (foot.ObstaclePrelift != 0 && foot.ContactPosition.y < foot.Obstacle.Near.y + foot.Obstacle.Height
                    + s.ObstacleClearanceFraction * body.MinimumLegReach)
                    target = foot.ObstacleLiftoffRoll;
            }
            if (foot.Planted == 0 && foot.Obstacle.Valid != 0)
            {
                ref readonly var plannedRoll = ref (limb.UpperRole == body.LeftLeg.UpperRole
                    ? ref state.LeftObstacleCurve.RollCurve : ref state.RightObstacleCurve.RollCurve);
                if (plannedRoll.IsValid) { target = plannedRoll.Evaluate(foot.SwingProgress); cachedObstacleRoll = true; }
            }
            if (foot.RecoveringSupport != 0)
            {
                float touchdown = GaitMath.Roll(foot.Phase, state.DutyFactor, false, 1f, running, backward, s, out _);
                target = math.lerp(foot.RecoveryRollRadians, touchdown, GaitMath.SmootherStep(foot.SwingProgress));
                pivot = GaitMath.RollPivot(target);
            }
            if (state.Transition != UHPAGaitTransition.Moving && state.Transition != UHPAGaitTransition.Starting)
                target = 0f;
            // Terrain §4: the ankle stays within its weight-bearing dorsiflexion range. Uphill and on
            // stairs the shin tilts far over a flat foot (65-68 deg measured without this); people raise the
            // heel instead (Robbins, Grimmitt & Hoogkamer: MTP dorsiflexion rises as ankle range runs out).
            // Rolling onto the toes by the excess pitches the foot by that angle and also lifts the ankle,
            // so one step of this bound never undershoots. The pelvis is the previous update's. Swinging
            // feet obey it too: the foot then reaches touchdown flat or toe-first on a steep incline instead
            // of heel-first with its toes up (58 deg at heel strike on 30 deg).
            float bound = float.MaxValue;
            float3 toeLever = foot.Pivots.HasValue != 0
                ? foot.Pivots.ToeOffsetInRoot - (limb.EndReference - limb.ContactReference)
                : FootClearance.SoleOffset(limb, s.FootLengthHeightFraction * body.Height, 1);
            bool longToeShortShin = limb.UpperLength > limb.LowerLength
                && math.lengthsq(toeLever) > limb.LowerLength * limb.LowerLength;
            // Not during a soft reset: a root jump changes the hip-to-foot geometry at once, and following
            // it would move the rendered ankle the reset exists to preserve.
            if (state.Transition != UHPAGaitTransition.Resetting)
            {
                float limit = math.radians(s.AnkleDorsiflexionDegrees);
                if (foot.Planted != 0)
                {
                    // Reversed roll feedback was measured when the toe lever exceeds the short shin.
                    // Keep the established heel-rise controller outside that measured geometry.
                    if (!longToeShortShin)
                    {
                        bound = foot.RollRadians - (Dorsiflexion(foot, limb, state, body, s, input, input.RootPosition) - limit);
                        target = math.min(target, bound);
                    }
                    else
                    {
                        // A long thigh, short shin and long toe lever can make heel rise INCREASE
                        // dorsiflexion. Prefer the feasible phase pose, or its flat support, before
                        // applying the usual heel-rise correction; otherwise it feeds its own error.
                        var phaseFoot = foot;
                        phaseFoot.RollRadians = target;
                        phaseFoot.Pivot = GaitMath.RollPivot(target);
                        float phaseFlexion = Dorsiflexion(phaseFoot, limb, state, body, s, input, input.RootPosition);
                        var flatFoot = foot;
                        flatFoot.RollRadians = 0f;
                        flatFoot.Pivot = UHPAFootPivot.Ankle;
                        float flatFlexion = Dorsiflexion(flatFoot, limb, state, body, s, input, input.RootPosition);
                        if (phaseFlexion > limit)
                        {
                            if (flatFlexion <= limit && flatFlexion < phaseFlexion) target = 0f;
                            else
                            {
                                bound = foot.RollRadians - (Dorsiflexion(foot, limb, state, body, s, input, input.RootPosition) - limit);
                                target = math.min(target, bound);
                            }
                        }
                    }
                }
                else if (!cachedObstacleRoll)
                {
                    // A swinging foot is checked in its touchdown pose (landing target, touchdown roll, root
                    // advanced to touchdown), blended in over the swing, so a steep uphill touchdown is flat or
                    // toe-first. Bounding the mid-swing pose pitched the toes down while the knee was lifted,
                    // and missed the heel strike itself (45 deg on 30 deg uphill).
                    float touchdown = GaitMath.TouchdownRoll(running, backward, s);
                    var landing = new UHPAFootGaitState
                    {
                        ContactPosition = foot.LandingTarget, ContactRotation = foot.LandingRotation,
                        Normal = foot.LandingNormal, Planted = 1, Pivot = GaitMath.RollPivot(touchdown), Pivots = foot.Pivots,
                        RollRadians = touchdown
                    };
                    float3 root = input.RootPosition + state.SmoothedVelocity * (1f - foot.SwingProgress) * foot.SwingSeconds;
                    var obstaclePlan = limb.UpperRole == body.LeftLeg.UpperRole ? state.LeftObstacleCurve.PairPlan : state.RightObstacleCurve.PairPlan;
                    if (foot.Obstacle.Valid != 0 && obstaclePlan.Valid != 0) root = obstaclePlan.EndRoot;
                    float excess = Dorsiflexion(landing, limb, state, body, s, input, root) - limit;
                    if (excess > 0f)
                        target = math.lerp(target, math.min(target, touchdown - excess), GaitMath.SmootherStep(foot.SwingProgress));
                }
            }
            float maxChange = math.radians(s.RollRateDegrees) * dt;
            // Catching up with the ankle range is three times faster than the phase roll: at the phase rate
            // the heel rise lagged the pelvis dropping down stairs by 8-15 deg (56 deg measured). Applying the
            // bound outright instead made the roll chatter (it over-corrects, then the phase slew pushes back)
            // and broke the arm/leg antiphase of a short-legged lab body on flat ground.
            float change = math.clamp(target - foot.RollRadians, -maxChange, maxChange);
            // The catch-up applies while the bound is the active target and the roll breaks it, and only goes
            // as far as the bound. The asymmetric leg's complete correction shares this catch-up rate:
            // an uncapped feed-forward term amplified its ankle error into a 35 degree frame.
            // Applying it also when the phase roll asks for even
            // more heel rise lowered the trailing ankle down 0.4 L risers (49.8 -> 47 deg) but broke the
            // arm/leg antiphase on flat ground (HealthyGaitPipelineTests), so it stays bound-only.
            if (foot.RollRadians > bound && target >= bound - 1e-6f)
            {
                // Preserve the established moving-bound feed-forward on ordinary legs. On the
                // asymmetric anatomy it amplified reversed feedback, so its complete correction is capped.
                float boundDrop = !longToeShortShin && foot.RollBoundValid != 0
                    ? math.max(0f, foot.RollBound - bound) : 0f;
                change = math.min(change, math.max(bound - foot.RollRadians, -(3f * maxChange + boundDrop)));
            }
            foot.RollRadians += change;
            ConstrainObstacleSupportRoll(ref foot, previousRoll, limb, state, body, s, input);
            if (bound < float.MaxValue) { foot.RollBound = bound; foot.RollBoundValid = 1; }
            else foot.RollBoundValid = 0;
            // The requested phase can change before the slew-limited angle crosses zero.
            // A negative roll about the heel (or positive about the toe) drives the opposite end underground.
            if (foot.Planted != 0) pivot = GaitMath.RollPivot(foot.RollRadians);
            foot.Pivot = pivot;
        }

        private static float Dorsiflexion(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float3 root)
        {
            var output = FootOutput(foot, limb, body, s);
            quaternion toRoot = math.inverse(input.RootRotation);
            // The jump layer's crouch and landing absorption lower the pelvis on top of the gait's.
            float3 hip = body.HipsReference + state.PelvisOffsetInRoot + new float3(0f, state.Jump.Offset, 0f)
                + math.mul(state.PelvisRotation, limb.UpperReference - body.HipsReference);
            float3 ankle = math.mul(toRoot, output.Position - root);
            float3 bend = foot.Obstacle.Valid != 0
                ? state.Jump.Phase != UHPAJumpPhase.None
                    ? math.normalizesafe(MantleCycle.KneeBend(limb, ankle - hip, state.PelvisRotation), new float3(0, 0, 1))
                    : ObstacleKneeBend(limb, ankle - hip, state.PelvisRotation)
                : limb.BendDirectionInRoot;
            if (foot.ObstacleLeading > 0f || state.LeftFoot.Obstacle.Valid != 0 || state.RightFoot.Obstacle.Valid != 0
                || input.TerrainObstacleHit.Valid != 0 || state.TerrainFeedback.Blocked != 0)
                return ObstacleAnkleDorsiflexion(limb, hip, ankle, math.mul(toRoot, output.Rotation),
                    foot.Obstacle.Valid != 0 ? bend : new float3(0, 0, 1));
            return GaitMath.AnkleDorsiflexion(limb, hip, ankle, math.mul(toRoot, output.Rotation), bend);
        }

        private static bool FiniteOutput(in UHPAGaitOutput output)
        {
            return GaitMath.Finite(output.LeftFoot.Position) && GaitMath.Finite(output.RightFoot.Position)
                && GaitMath.ValidRotation(output.LeftFoot.Rotation) && GaitMath.ValidRotation(output.RightFoot.Rotation)
                && GaitMath.Finite(output.PelvisOffsetInRoot) && GaitMath.ValidRotation(output.PelvisRotation)
                && GaitMath.Finite(output.LeftHand.TargetInRoot) && GaitMath.Finite(output.RightHand.TargetInRoot)
                && math.isfinite(output.TorsoLeanRadians) && math.isfinite(output.TorsoCounterYawRadians)
                && math.isfinite(output.CrawlBlend) && math.isfinite(output.CrawlSpeedCap)
                && (output.CrawlBlend <= 0f || (FiniteSupport(output.LeftKnee) && FiniteSupport(output.RightKnee)
                    && FiniteSupport(output.LeftPalm) && FiniteSupport(output.RightPalm)));
        }

        private static bool FiniteSupport(in UHPAFootGaitOutput support) => GaitMath.Finite(support.Position)
            && GaitMath.Finite(support.ContactPosition) && GaitMath.ValidRotation(support.Rotation)
            && math.isfinite(support.Weight);

        private static bool ValidNormal(float3 normal)
            => GaitMath.Finite(normal) && math.lengthsq(normal) > 1e-12f && math.isfinite(math.lengthsq(normal));

        private static bool ValidShin(in UHPAShinProfile shin) => shin.Valid == 0
            || (GaitMath.Finite(shin.PointA) && GaitMath.Finite(shin.PointB) && GaitMath.Finite(shin.PointC));

        private static bool ValidHit(in UHPAGroundHit hit)
            => hit.Valid == 0 || (GaitMath.Finite(hit.Point) && ValidNormal(hit.Normal));

        /// <summary>
        /// Terrain §5: a swing profile with two or more height steps (each above the sole clearance margin)
        /// is a stair; the tread is the horizontal distance between consecutive step edges. The detection
        /// lapses after one stride cycle without stairs (or immediately on a flat profile cycle).
        /// <para>Samples: the liftoff point (parameter 0), the 8 profile heights, and the landing target's
        /// own ground hit (parameter 1) when it is fresh. Without the landing sample a swing that lands just
        /// past the second nosing saw one edge only, and the first step onto a flight skipped a tread.</para>
        /// <para>Each edge is only known to lie between two samples, so each tread measurement is an
        /// interval [next lower - previous upper, next upper - previous lower] (bounded-error, or
        /// set-membership, estimation). The flight's intervals are intersected and the middle is used. The
        /// previous estimator (largest measurement) was biased up by up to one sample spacing: treads of
        /// 0.338 m read 0.40-0.44 m, the stride cap of two treads let the feet creep forward, and every few
        /// steps a foot landed two treads above the other.</para>
        /// </summary>
        private static void DetectStairs(ref UHPAGaitState state, in UHPASwingProfile profile, in UHPAGroundHit landingHit,
            in UHPAFootGaitState foot, in UHPAGaitSettings s, in UHPABodyData body, float dt)
        {
            state.StairSeconds += dt;
            state.StairCycleAge += dt * math.max(state.Frequency, s.WalkFrequencyMin);
            if (state.StairCycleAge > 1f)
            {
                state.StairTread = 0f;
                state.StairLastRiserValid = state.StairFlightEntered = 0;
                state.StairFlightStartHeight = state.StairCycleAge = 0f;
            }
            if (state.StairTread <= 0f) state.StairEdgeValid = 0;
            float tolerance = .005f * body.MinimumLegReach;
            if (state.StairEdgeValid != 0 && ((state.LeftFoot.Planted != 0
                && math.abs(state.LeftFoot.ContactPosition.y - state.StairFlightStartHeight) > tolerance)
                || (state.RightFoot.Planted != 0
                && math.abs(state.RightFoot.ContactPosition.y - state.StairFlightStartHeight) > tolerance)))
                state.StairFlightEntered = 1;
            if (profile.Valid == 0 || foot.Planted != 0 || state.FreshProbes == 0) return;
            if (TerrainFoothold.MixedHeights(profile, foot.LiftoffPoint.y,
                landingHit.Valid != 0 ? landingHit.Point.y : foot.LandingTarget.y, tolerance))
            {
                state.StairTread = 0f;
                state.StairEdgeValid = state.StairLastRiserValid = state.StairFlightEntered = 0;
                state.StairFlightStartHeight = state.StairCycleAge = 0f;
                return;
            }
            float chord = math.length((foot.LandingTarget - foot.LiftoffPoint).xz);
            float spacing = chord / (UHPASwingProfile.Samples + 1f);
            // The host probes the landing target of the previous update; once the target has moved away
            // (re-plan) that height belongs elsewhere and is left out.
            bool landing = landingHit.Valid != 0 && math.length((landingHit.Point - foot.LandingTarget).xz) <= .5f * spacing;
            int count = UHPASwingProfile.Samples + (landing ? 1 : 0);
            float lower = 0f, upper = 0f, previousLower = 0f, previousUpper = 0f;
            int edges = 0;
            float previous = foot.LiftoffPoint.y;
            // A riser is a jump that follows a level stretch (a tread). A slope changes height between
            // every pair of samples, so without the level stretch each interval read as a riser and the
            // stride was capped at two sample spacings (the gait reset itself on every slope >= 10 deg).
            bool levelBefore = true;
            float treadLower = 0f, treadUpper = 0f;
            // Riser intervals along the chord with the direction of their height change (+1 up).
            var riserLower = new float4x3();
            var riserUpper = new float4x3(); // surface height above each riser
            int riserCount = 0;
            float riserSign = 0f;
            // A riser must be followed by a level stretch too: on a slope the first sample after the level
            // liftoff also reads as a riser, and paired across steps it made a slope a flight.
            bool slopeAfterRiser = false;
            int lastRiser = -2;
            for (int k = 0; k < count; k++)
            {
                float height = k < UHPASwingProfile.Samples ? profile.PerceptionHeight(k) : landingHit.Point.y;
                bool jump = math.abs(height - previous) > tolerance;
                if (jump && k == lastRiser + 1) slopeAfterRiser = true;
                bool riser = jump && levelBefore;
                if (riser) lastRiser = k;
                levelBefore = !jump;
                if (riser)
                {
                    float rise = math.abs(height - previous);
                    if ((state.StairEdgeValid != 0 || edges > 0) && state.StairRise > 0f
                        && math.abs(rise - state.StairRise) > tolerance)
                    {
                        ClearStairFlight(ref state);
                        edges = riserCount = 0;
                        treadLower = treadUpper = 0f;
                    }
                    lower = k * spacing;
                    upper = (k + 1) * spacing;
                    if (riserCount < 12)
                    {
                        riserLower[riserCount / 4][riserCount % 4] = lower;
                        riserUpper[riserCount / 4][riserCount % 4] = math.max(height, previous);
                        riserCount++;
                    }
                    riserSign = math.sign(height - previous);
                    state.StairRise = math.abs(height - previous);
                    if (edges > 0)
                    {
                        // Every pair of consecutive edges measures the same tread: intersect them, or keep
                        // the latest pair if they disagree (the swing spans two flights).
                        float pairLower = lower - previousUpper, pairUpper = upper - previousLower;
                        if (edges > 1 && pairLower <= treadUpper && pairUpper >= treadLower)
                        {
                            treadLower = math.max(treadLower, pairLower);
                            treadUpper = math.min(treadUpper, pairUpper);
                        }
                        else
                        {
                            treadLower = pairLower;
                            treadUpper = pairUpper;
                        }
                    }
                    previousLower = lower;
                    previousUpper = upper;
                    edges++;
                }
                previous = height;
            }
            // Treads shorter than the foot are not stepped one per step (terrain §5).
            float footLength = 2f * GaitMath.FootHalfLength(body.LeftLeg, s, body);
            var other = math.distance(foot.LiftoffPoint, state.LeftFoot.LiftoffPoint) < tolerance ? state.RightFoot : state.LeftFoot;
            bool flatLanding = state.StairFlightEntered != 0 && edges == 0 && landing && other.Planted != 0
                && math.abs(other.ContactPosition.y - foot.LiftoffPoint.y) <= tolerance
                && math.abs(landingHit.Point.y - foot.LiftoffPoint.y) <= tolerance
                && chord > math.max(state.StairTreadMax, footLength);
            if (flatLanding)
                for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    flatLanding &= math.abs(profile.PerceptionHeight(k) - foot.LiftoffPoint.y) <= tolerance;
            if (flatLanding)
            {
                // A level transfer longer than a tread proves a landing. Forget the old flight's
                // anchor and last single riser before pairing observations on the next flight.
                ClearStairFlight(ref state);
                return;
            }
            if (edges == 1 && riserCount == 1 && chord > 1e-4f && !slopeAfterRiser)
            {
                float3 along = math.normalize((foot.LandingTarget - foot.LiftoffPoint) * new float3(1, 0, 1));
                float3 start = (foot.LiftoffPoint + along * riserLower[0][0]) * new float3(1, 0, 1);
                if (state.StairEdgeValid != 0)
                {
                    // One riser in this chord (it spans just one edge): still on the flight if that riser
                    // sits on the known edge grid, so the detection does not lapse half way up (it did, and
                    // the steps after it fell back to the flat stride and landed on the other foot's tread).
                    // The riser also refines the tread over the long baseline from the anchor and narrows the
                    // edge grid. Walking sideways every chord holds one riser: without this the tread stayed
                    // at its first estimate (+-1 profile spacing), the grid drifted off the true edges by a
                    // spacing within five treads, and the flight was lost half way (the feet, a tread ahead
                    // of the phase landing, then stepped back down).
                    if (math.dot(along * riserSign, state.StairUphill) >= .7f
                        && FoldRiser(ref state, start, spacing * math.dot(along, state.StairUphill), riserUpper[0][0], false, footLength))
                    {
                        RecentreStairEdge(ref state);
                        RememberStairRiser(ref state, start, spacing * math.dot(along, state.StairUphill), riserUpper[0][0]);
                        state.StairSeconds = state.StairCycleAge = 0f;
                    }
                    return;
                }
                // No flight known and steps too short to hold two edges (walking sideways, small strides):
                // pair this riser with the one the previous step saw. Consecutive steps shorter than two
                // treads see neighbouring edges, so their distance bounds one tread (within both intervals).
                float3 up = along * riserSign;
                float width = spacing * math.dot(along, up);
                bool paired = false;
                // A new view of the same lip can have a different horizontal sample interval. Its
                // unchanged upper surface identifies it as the same riser, not a second stair tread.
                if (state.StairLastRiserValid != 0 && math.dot(up, state.StairLastUphill) > .7f
                    && math.abs(riserUpper[0][0] - state.StairLastRiserHeight) > tolerance)
                {
                    float a = math.dot(start - state.StairLastRiser, up);
                    float lo = math.min(a, a + width) - state.StairLastHigh;
                    float hi = math.max(a, a + width) - state.StairLastLow;
                    // Walking down the flight the new riser lies downhill of the last one (a < 0): the tread
                    // is the distance either way. Taken signed, every descent pairing failed and a sideways
                    // descent found the flight only when a trailing step happened to see a riser above the
                    // leading foot's, a tread or two late (feet two steps apart by then).
                    if (lo + hi < 0f)
                    {
                        float flipped = -lo;
                        lo = -hi;
                        hi = flipped;
                    }
                    // Paired when the interval admits a tread of at least a foot length (bounded-error, like the
                    // rest here; the estimate is floored at the foot length below) and its middle is at most three
                    // (beyond that the risers are more likely several treads apart). Requiring the middle to be a
                    // foot length too rejected treads just over one (0.34 m treads, 0.32 m foot) whenever the
                    // samples fell short, and the steps planned flat skipped a tread meanwhile.
                    if (hi >= footLength && .5f * (lo + hi) <= 3f * footLength)
                    {
                        treadLower = lo;
                        treadUpper = hi;
                        paired = true;
                    }
                }
                state.StairLastRiser = start;
                state.StairLastUphill = up;
                state.StairLastLow = math.min(0f, width);
                state.StairLastHigh = math.max(0f, width);
                state.StairLastRiserHeight = riserUpper[0][0];
                state.StairLastRiserValid = 1;
                state.StairSeconds = state.StairCycleAge = 0f;
                if (!paired) return;
                edges = 2;
            }
            if (edges < 2 || treadUpper <= 0f) return;
            treadLower = math.max(treadLower, 0f);
            if (state.StairTread > 0f && treadLower <= state.StairTreadMax && treadUpper >= state.StairTreadMin)
            {
                state.StairTreadMin = math.max(state.StairTreadMin, treadLower);
                state.StairTreadMax = math.min(state.StairTreadMax, treadUpper);
            }
            else
            {
                // First measurement, or one that contradicts the flight so far (a different flight).
                state.StairTreadMin = treadLower;
                state.StairTreadMax = treadUpper;
            }
            state.StairTread = math.max(.5f * (state.StairTreadMin + state.StairTreadMax), footLength);
            state.StairSeconds = state.StairCycleAge = 0f;

            // Footstep planning: the riser edges, each known to within one sample interval, all lie on one
            // grid of period StairTread. Fold every interval into the grid phase around the stored edge and
            // intersect (same bounded-error estimation as the tread). A contradiction means another flight.
            float3 direction = (foot.LandingTarget - foot.LiftoffPoint) * new float3(1, 0, 1);
            if (chord < 1e-4f || riserSign == 0f) return;
            float3 uphill = math.normalize(direction) * riserSign;
            if (state.StairEdgeValid != 0 && math.dot(uphill, state.StairUphill) < .7f) state.StairEdgeValid = 0;
            for (int r = 0; r < riserCount; r++)
            {
                float3 start = foot.LiftoffPoint + math.normalize(direction) * riserLower[r / 4][r % 4];
                start.y = 0f;
                bool confirmedRiser = true;
                if (state.StairEdgeValid == 0)
                {
                    state.StairFlightStartHeight = foot.LiftoffPoint.y;
                    state.StairFlightEntered = 0;
                    state.StairEdge = state.StairAnchor = start;
                    state.StairEdgeHeight = riserUpper[r / 4][r % 4];
                    state.StairUphill = uphill;
                    float width = spacing * math.dot(math.normalize(direction), uphill);
                    state.StairEdgeLow = state.StairAnchorLow = math.min(0f, width);
                    state.StairEdgeHigh = state.StairAnchorHigh = math.max(0f, width);
                    state.StairEdgeValid = 1;
                }
                else confirmedRiser = FoldRiser(ref state, start, spacing * math.dot(math.normalize(direction), state.StairUphill), riserUpper[r / 4][r % 4], true, footLength);
                RecentreStairEdge(ref state);
                if (confirmedRiser)
                    RememberStairRiser(ref state, start, spacing * math.dot(math.normalize(direction), state.StairUphill), riserUpper[r / 4][r % 4]);
            }
        }

        /// <summary>
        /// One riser edge, known to lie in [start, start + width] along the flight's uphill direction, folded
        /// into the flight model: the tread is bounded over the long baseline from the anchor, then the edge
        /// is intersected with the edge grid. Returns whether the riser agrees with both. A contradiction
        /// restarts the edge interval at this riser when <paramref name="restart"/> (another flight), else
        /// leaves the grid unchanged. <paramref name="upper"/>: the surface height above the riser.
        /// </summary>
        private static bool FoldRiser(ref UHPAGaitState state, float3 start, float width, float upper, bool restart, float footLength)
        {
            // Long baseline: a riser n treads from the anchor bounds the tread to its interval minus
            // the anchor's, over n. The bound narrows as n grows (pairs within one swing only gave
            // the depth to about 2 cm, and that error added up step after step).
            float period = state.StairTread;
            float ra = math.dot(start - state.StairAnchor, state.StairUphill);
            float rb = ra + width;
            float rLow = math.min(ra, rb), rHigh = math.max(ra, rb);
            float treads = math.round(.5f * (rLow + rHigh) / period);
            bool consistent;
            if (treads == 0f)
            {
                consistent = rLow <= state.StairAnchorHigh && rHigh >= state.StairAnchorLow;
                if (consistent)
                {
                    state.StairAnchorLow = math.max(state.StairAnchorLow, rLow);
                    state.StairAnchorHigh = math.min(state.StairAnchorHigh, rHigh);
                }
            }
            else
            {
                float n = math.abs(treads);
                float low = treads > 0f ? (rLow - state.StairAnchorHigh) / n : (state.StairAnchorLow - rHigh) / n;
                float high = treads > 0f ? (rHigh - state.StairAnchorLow) / n : (state.StairAnchorHigh - rLow) / n;
                consistent = low <= state.StairTreadMax && high >= state.StairTreadMin;
                if (consistent)
                {
                    state.StairTreadMin = math.max(state.StairTreadMin, low);
                    state.StairTreadMax = math.min(state.StairTreadMax, high);
                    state.StairTread = math.max(.5f * (state.StairTreadMin + state.StairTreadMax), footLength);
                    period = state.StairTread;
                }
            }
            float a = math.dot(start - state.StairEdge, state.StairUphill);
            float b = a + width;
            float lo = math.min(a, b), hi = math.max(a, b);
            float wrap = period * math.round(.5f * (lo + hi) / period);
            lo -= wrap; hi -= wrap;
            if (lo <= state.StairEdgeHigh && hi >= state.StairEdgeLow)
            {
                state.StairEdgeLow = math.max(state.StairEdgeLow, lo);
                state.StairEdgeHigh = math.min(state.StairEdgeHigh, hi);
                return consistent;
            }
            if (restart)
            {
                // Another flight: this riser, wrap / period treads from the stored edge, now defines the grid.
                state.StairEdgeLow = lo;
                state.StairEdgeHigh = hi;
                state.StairEdgeHeight = upper - math.round(wrap / period) * state.StairRise;
            }
            return false;
        }

        // Re-centre the stored edge on the middle of its interval.
        private static void RecentreStairEdge(ref UHPAGaitState state)
        {
            float centre = .5f * (state.StairEdgeLow + state.StairEdgeHigh);
            state.StairEdge += state.StairUphill * centre;
            state.StairEdgeLow -= centre;
            state.StairEdgeHigh -= centre;
        }

        /// <summary>
        /// Terrain §2: world points under the heel and toe of a swinging foot's landing pose, for the host's
        /// batched sole probes (fill UHPAGaitInput.*HeelHit / *ToeHit with the surface below them).
        /// </summary>
        public static void LandingSolePoints(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, out float3 heel, out float3 toe)
        {
            quaternion sole = math.mul(foot.LandingRotation, math.inverse(limb.EndRotationInRoot));
            float length = s.FootLengthHeightFraction * body.Height;
            float3 contact = limb.ContactReference - limb.EndReference;
            // The sole ends plus 0.005 L: the swing lift releases a riser edge within that last 0.005 L of
            // travel (ObstacleLift), so a landing must keep at least that from a riser. Only a raised surface
            // under these points moves a landing (a riser must never enter the sole; overhanging a drop-off
            // is allowed, terrain §5). The former margin of one profile spacing (~0.14 m) made the probed sole
            // longer than a 0.34 m tread, so no landing could satisfy it.
            float margin = .005f * body.MinimumLegReach;
            float3 back = math.mul(sole, FootClearance.SoleOffset(limb, length, 0) - contact);
            float3 front = math.mul(sole, FootClearance.SoleOffset(limb, length, 1) - contact);
            float3 along = math.normalizesafe(front - back);
            heel = foot.LandingTarget + back - along * margin;
            toe = foot.LandingTarget + front + along * margin;
        }

        /// <summary>
        /// Terrain §2: as <see cref="LandingSolePoints(in UHPAFootGaitState, in UHPALimbData, in UHPABodyData, in UHPAGaitSettings, out float3, out float3)"/>,
        /// plus the inner and outer sole edges (same 0.005 L margin outward), for the host's side probes
        /// (fill UHPAGaitInput.*InnerHit / *OuterHit).
        /// </summary>
        public static void LandingSolePoints(in UHPAFootGaitState foot, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings s, out float3 heel, out float3 toe, out float3 inner, out float3 outer)
        {
            LandingSolePoints(foot, limb, body, s, out heel, out toe);
            quaternion sole = math.mul(foot.LandingRotation, math.inverse(limb.EndRotationInRoot));
            float length = s.FootLengthHeightFraction * body.Height;
            float3 contact = limb.ContactReference - limb.EndReference;
            float margin = .005f * body.MinimumLegReach;
            float3 a = math.mul(sole, FootClearance.SoleOffset(limb, length, 2) - contact);
            float3 b = math.mul(sole, FootClearance.SoleOffset(limb, length, 3) - contact);
            float3 across = math.normalizesafe(a - b);
            inner = foot.LandingTarget + a + across * margin;
            outer = foot.LandingTarget + b - across * margin;
        }

        private static bool ValidProfile(in UHPASwingProfile profile)
            => profile.Valid == 0 || (math.all(math.isfinite(profile.HeightsA)) && math.all(math.isfinite(profile.HeightsB))
                && (profile.HasCentreHeights == 0 || math.all(math.isfinite(profile.CentreHeightsA)) && math.all(math.isfinite(profile.CentreHeightsB)))
                && (profile.HasSampleChord == 0 || math.all(math.isfinite(profile.SampleStart)) && math.all(math.isfinite(profile.SampleEnd))));

        private static bool ValidFoothold(in UHPATerrainFoothold sample) => sample.HasSample == 0
            || GaitMath.Finite(sample.SampleTarget) && math.isfinite(sample.ClearanceHeight) && (sample.Supported == 0
                || GaitMath.Finite(sample.Point) && ValidNormal(sample.Normal));

        private static bool ValidPivots(in UHPAFootPivotOverride pivots) => pivots.HasValue == 0
            || (GaitMath.Finite(pivots.HeelOffsetInRoot) && GaitMath.Finite(pivots.ToeOffsetInRoot));

        private static bool ValidWalls(in UHPAWallPlanes walls)
            => ValidHit(walls.Front) && ValidHit(walls.Back) && ValidHit(walls.Left) && ValidHit(walls.Right);

        private static bool ValidInput(in UHPAGaitInput input)
        {
            return GaitMath.Finite(input.RootPosition) && GaitMath.ValidRotation(input.RootRotation)
                && GaitMath.Finite(input.ActualVelocity) && math.isfinite(input.YawRate)
                && math.isfinite(input.ObstacleDesiredSpeed) && input.ObstacleDesiredSpeed >= 0f
                && GaitMath.Finite(input.GroundPoint) && ValidNormal(input.GroundNormal)
                && math.isfinite(input.DeltaTime) && input.DeltaTime >= 0f && input.DeltaTime <= 10f
                && math.isfinite(input.VerticalVelocity) && math.isfinite(input.LandingSeconds)
                && VaultCycle.ValidCommand(input.Vault)
                && (input.Walls.Valid == 0 || (ValidWalls(input.Walls.Feet) && ValidWalls(input.Walls.Chest) && ValidWalls(input.Walls.Hands)))
                && ValidObstacle(input.LeftObstacle) && ValidObstacle(input.RightObstacle) && ValidHit(input.TerrainObstacleHit)
                && ValidPivots(input.LeftPivots) && ValidPivots(input.RightPivots)
                && ValidFoothold(input.LeftFoothold) && ValidFoothold(input.RightFoothold)
                && ValidHit(input.LeftGroundHit) && ValidHit(input.RightGroundHit)
                && ValidHit(input.LeftPalmGroundHit) && ValidHit(input.RightPalmGroundHit)
                && ValidHit(input.LeftKneeGroundHit) && ValidHit(input.RightKneeGroundHit)
                && ValidHit(input.LeftKneeFrontHit) && ValidHit(input.RightKneeFrontHit)
                && ValidShin(input.LeftShinProfile) && ValidShin(input.RightShinProfile)
                && ValidProfile(input.LeftSwingProfile) && ValidProfile(input.RightSwingProfile)
                && ValidHit(input.LeftHeelHit) && ValidHit(input.LeftToeHit) && ValidHit(input.RightHeelHit) && ValidHit(input.RightToeHit)
                && ValidHit(input.LeftInnerHit) && ValidHit(input.LeftOuterHit) && ValidHit(input.RightInnerHit) && ValidHit(input.RightOuterHit)
                && (input.SupportId == 0 || (GaitMath.Finite(input.SupportPosition)
                    && GaitMath.ValidRotation(input.SupportRotation)))
                && (input.HasSupportTransport == 0 || (GaitMath.Finite(input.SupportVelocity)
                    && math.isfinite(input.SupportYawRate) && GaitMath.Finite(input.SupportDeltaPosition)
                    && GaitMath.ValidRotation(input.SupportDeltaRotation)));
        }

        private static void Normalize(ref UHPAGaitInput input)
        {
            input.RootRotation = GaitMath.Unit(input.RootRotation);
            input.GroundNormal = math.normalize(input.GroundNormal);
            if (input.SupportId != 0) input.SupportRotation = GaitMath.Unit(input.SupportRotation);
            else input.SupportRotation = quaternion.identity;
            if (input.HasSupportTransport != 0)
                input.SupportDeltaRotation = GaitMath.Unit(input.SupportDeltaRotation);
            else input.SupportDeltaRotation = quaternion.identity;
        }

        private static float3 CarryPoint(float3 point, in UHPAGaitInput input)
            => input.HasSupportTransport != 0
                ? input.SupportDeltaPosition + math.mul(input.SupportDeltaRotation, point) : point;
        private static float3 CarryVector(float3 vector, in UHPAGaitInput input)
            => input.HasSupportTransport != 0 ? math.mul(input.SupportDeltaRotation, vector) : vector;
        private static quaternion CarryRotation(quaternion rotation, in UHPAGaitInput input)
            => input.HasSupportTransport != 0 ? math.mul(input.SupportDeltaRotation, rotation) : rotation;

        private static UHPAGaitInput Interpolate(in UHPAGaitInput previous, in UHPAGaitInput current,
            float from, float to)
        {
            var sample = current;
            sample.RootPosition = math.lerp(previous.RootPosition, current.RootPosition, to);
            sample.RootRotation = math.slerp(previous.RootRotation, current.RootRotation, to);
            sample.ActualVelocity = math.lerp(previous.ActualVelocity, current.ActualVelocity, to);
            sample.YawRate = math.lerp(previous.YawRate, current.YawRate, to);
            sample.SupportVelocity = math.lerp(previous.SupportVelocity, current.SupportVelocity, to);
            sample.SupportYawRate = math.lerp(previous.SupportYawRate, current.SupportYawRate, to);
            sample.GroundPoint = math.lerp(previous.GroundPoint, current.GroundPoint, to);
            sample.GroundNormal = math.normalizesafe(math.lerp(previous.GroundNormal, current.GroundNormal, to), current.GroundNormal);
            if (current.HasSupportTransport != 0)
            {
                quaternion inverseDelta = math.inverse(current.SupportDeltaRotation);
                quaternion oldRotation = math.mul(inverseDelta, current.SupportRotation);
                float3 oldPosition = math.mul(inverseDelta, current.SupportPosition - current.SupportDeltaPosition);
                quaternion a = math.slerp(oldRotation, current.SupportRotation, from);
                quaternion b = math.slerp(oldRotation, current.SupportRotation, to);
                float3 pa = math.lerp(oldPosition, current.SupportPosition, from);
                float3 pb = math.lerp(oldPosition, current.SupportPosition, to);
                sample.SupportPosition = pb;
                sample.SupportRotation = b;
                sample.SupportDeltaRotation = math.mul(b, math.inverse(a));
                sample.SupportDeltaPosition = pb - math.mul(sample.SupportDeltaRotation, pa);
                if (previous.SupportId == current.SupportId && previous.SupportRevision == current.SupportRevision)
                {
                    // Interpolating in support space avoids chord motion on a rotating platform.
                    float3 oldLocal = math.mul(math.inverse(oldRotation), previous.RootPosition - oldPosition);
                    float3 newLocal = math.mul(math.inverse(current.SupportRotation), current.RootPosition - current.SupportPosition);
                    sample.RootPosition = pb + math.mul(b, math.lerp(oldLocal, newLocal, to));
                    quaternion oldLocalRotation = math.mul(math.inverse(oldRotation), previous.RootRotation);
                    quaternion newLocalRotation = math.mul(math.inverse(current.SupportRotation), current.RootRotation);
                    sample.RootRotation = math.mul(b, math.slerp(oldLocalRotation, newLocalRotation, to));
                }
            }
            return sample;
        }
    }
}
