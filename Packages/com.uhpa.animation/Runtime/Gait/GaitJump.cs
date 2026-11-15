using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    /// <summary>Jump layer phase (docs/uhpa/specs/jump.md).</summary>
    public enum UHPAJumpPhase : byte { None, Crouch, Air, Land }

    /// <summary>
    /// Jump layer state. The controller performs the jump (root, gravity, trajectory); this layer animates
    /// the body over the gait: preparation, standing tuck or running stride, extension before touchdown, and
    /// landing absorption, then the gait settles the feet.
    /// </summary>
    public struct UHPAJumpState
    {
        public UHPAJumpPhase Phase;
        public float Seconds;
        /// <summary>Pelvis offset (metres, along root up; negative = lower) and its velocity: one critically
        /// damped spring for the crouch, the takeoff extension and the landing absorption.</summary>
        public float Offset, OffsetVelocity;
        /// <summary>Natural frequency (1/s) of that spring in the current phase.</summary>
        public float Omega;
        public float CrouchDepth;
        public float CrouchStartOffset, CrouchStartVelocity;
        public byte IsDrop;
        public float StrideLanding;
        public float PelvisVelocity, RootVerticalVelocity;
        /// <summary>Running takeoff from one foot: 1 when the right leg drives (left pushes off), -1 the
        /// other way, 0 for a two-foot standing jump.</summary>
        public float Drive;
        public float LastVerticalVelocity;
        public float LandingSpeed;
        public float TakeoffSpeed;
        public float2 ArmAngles, ArmVelocities;
        public UHPAFootGaitOutput LeftTakeoff, RightTakeoff;
        public float3 LeftFootVelocity, RightFootVelocity, LeftTakeoffVelocity, RightTakeoffVelocity;
        /// <summary>Time the host has reported the body airborne without a jump (s).</summary>
        public float UngroundedSeconds;
        /// <summary>Foot outputs at touchdown, blended into the gait's over the absorption.</summary>
        public UHPAFootGaitOutput LeftLanded, RightLanded;
        public quaternion LeftLandingRotation, RightLandingRotation;
        public float3 LeftLandingNormal, RightLandingNormal;
        /// <summary>The gait's pelvis height at touchdown (root space), blended into the gait's own.</summary>
        public float LandedPelvis;
    }

    public static partial class GaitCycle
    {
        /// <summary>
        /// Jump phases (spec jump.md). Grounded is read only from hosts that report it (HasGroundedSample).
        /// Walking off a ledge enters the flight directly; a crouch the controller does not follow within
        /// twice the takeoff time unwinds.
        /// </summary>
        private static void UpdateJump(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var jump = ref state.Jump;
            float dt = input.DeltaTime;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            if (jump.Phase == UHPAJumpPhase.Land)
            {
                jump.LeftLanded.ContactPosition = CarryPoint(jump.LeftLanded.ContactPosition, input);
                jump.RightLanded.ContactPosition = CarryPoint(jump.RightLanded.ContactPosition, input);
                jump.LeftLanded.Position = CarryPoint(jump.LeftLanded.Position, input);
                jump.RightLanded.Position = CarryPoint(jump.RightLanded.Position, input);
                jump.LeftLanded.Rotation = CarryRotation(jump.LeftLanded.Rotation, input);
                jump.RightLanded.Rotation = CarryRotation(jump.RightLanded.Rotation, input);
                jump.LeftLandingRotation = CarryRotation(jump.LeftLandingRotation, input);
                jump.RightLandingRotation = CarryRotation(jump.RightLandingRotation, input);
                jump.LeftLandingNormal = CarryVector(jump.LeftLandingNormal, input);
                jump.RightLandingNormal = CarryVector(jump.RightLandingNormal, input);
            }
            bool reported = input.HasGroundedSample != 0;
            bool airborne = reported && input.Grounded == 0;
            jump.Seconds += dt;
            jump.UngroundedSeconds = airborne ? jump.UngroundedSeconds + dt : 0f;
            // Without a jump press, a flight starts only once the body has been off the ground longer than a
            // fall from the smallest absorption depth takes (t = sqrt(2 d / g)): controller grounded flags
            // flicker for a frame or two on bumps and steps, and those are not landings.
            float fallFloor = math.sqrt(2f * s.JumpAbsorbMinFraction * length / s.Gravity);
            float3 sole = .5f * (body.LeftLeg.ContactReference + body.RightLeg.ContactReference);
            float clearance = math.dot(input.RootPosition + math.mul(input.RootRotation, sole) - input.GroundPoint,
                math.mul(input.RootRotation, new float3(0, 1, 0)));
            // A confirmed lower landing plane distinguishes a real ledge from a flickering flag. Do
            // not run the grounded pelvis/foot planner over that discontinuity during the debounce.
            bool fell = jump.UngroundedSeconds > fallFloor || airborne && clearance > s.JumpAbsorbMinFraction * length;
            switch (jump.Phase)
            {
                case UHPAJumpPhase.None:
                    if (input.JumpRequested != 0)
                    {
                        // Retain only the depth that fits the accepted input window relative to the
                        // reference preparation. Running uses a shallower, asymmetric plant.
                        bool running = state.Mode == UHPAGaitMode.Run
                            || math.length(state.SmoothedVelocity) >= s.IdleSpeedFraction * math.sqrt(s.Gravity * length) * 4f;
                        jump.Drive = running ? (state.LeftFoot.Planted != 0 ? 1f : -1f) : 0f;
                        float reference = running ? s.JumpRunningPreparationSeconds : s.JumpStandingPreparationSeconds;
                        jump.CrouchDepth = s.JumpCrouchFraction * length * (running ? .5f : 1f)
                            * math.saturate(s.JumpTakeoffSeconds / math.max(reference, 1e-3f));
                        jump.CrouchStartOffset = jump.Offset;
                        jump.CrouchStartVelocity = jump.OffsetVelocity;
                        jump.IsDrop = 0;
                        jump.StrideLanding = 0f;
                        jump.LandingSpeed = 0f;
                        jump.ArmAngles = new float2(state.LastOutput.LeftHand.ShoulderRadians, state.LastOutput.RightHand.ShoulderRadians);
                        jump.ArmVelocities = float2.zero;
                        jump.Phase = UHPAJumpPhase.Crouch;
                        jump.Seconds = 0f;
                        // Four time constants give 91% response to a held target; use that same response
                        // for loading and propulsion within the accepted controller preparation window.
                        jump.Omega = 4f / math.max(s.JumpTakeoffSeconds, 1e-3f);
                        if (airborne) EnterFlight(ref state, body, s, input);
                    }
                    else if (fell) EnterFlight(ref state, body, s, input);
                    break;
                case UHPAJumpPhase.Crouch:
                    if (airborne) EnterFlight(ref state, body, s, input);
                    else if (jump.Seconds > 2f * math.max(s.JumpTakeoffSeconds, dt))
                    {
                        // The host declined the jump. The toe-supported extension is a rendered
                        // pelvis correction too; preserve it instead of dropping it at cancellation.
                        jump.Offset = state.LastOutput.PelvisOffsetInRoot.y - state.PelvisOffsetInRoot.y;
                        jump.OffsetVelocity = jump.PelvisVelocity - state.PelvisVelocity.y;
                        jump.Phase = UHPAJumpPhase.Land;
                        jump.Seconds = 0f;
                    }
                    break;
                case UHPAJumpPhase.Air:
                    // The impact speed is the last airborne vertical velocity: on the touchdown frame the
                    // host already reports the root at rest.
                    if (airborne)
                    {
                        jump.LastVerticalVelocity = input.VerticalVelocity;
                        float rootVelocity = math.dot(input.RootPosition - state.PreviousRootPosition,
                            math.mul(input.RootRotation, new float3(0, 1, 0))) / dt;
                        // Host-frame takeoff can fall between samples. Preserve world pelvis velocity
                        // across the actual interpolated root velocity, including the next frame's jump
                        // from a partial launch step to full speed, rather than subtracting vy twice.
                        jump.OffsetVelocity -= rootVelocity - jump.RootVerticalVelocity;
                        jump.RootVerticalVelocity = rootVelocity;
                    }
                    else if (reported) Land(ref state, body, s, input);
                    break;
                case UHPAJumpPhase.Land:
                    if (fell) EnterFlight(ref state, body, s, input);
                    else if (jump.Seconds * jump.Omega >= 4f && math.abs(jump.Offset) < 1e-3f * length && math.abs(jump.OffsetVelocity) < 1e-2f * math.sqrt(s.Gravity * length))
                        jump.Phase = UHPAJumpPhase.None;
                    break;
            }
            // The response window is deliberately shorter than a human maximal jump. Reverse the
            // spring target during support, using the measured lowering/support phase ratios, rather
            // than holding the deepest crouch until the controller has already left the ground.
            if (jump.Phase == UHPAJumpPhase.Crouch)
            {
                // Scale depth to the short response window, then finish supported extension within it.
                // Two quintics join with zero velocity/acceleration at the low point and at toe-off.
                // A spring chasing a deep dip was still flexed when the host launched.
                float duration = math.max(s.JumpTakeoffSeconds, 1e-3f);
                float compression = jump.Drive == 0f ? s.JumpCompressionFraction : s.JumpRunningCompressionFraction;
                float time = jump.Seconds + dt, u = math.saturate(time / duration);
                bool down = u < compression;
                float part = down ? compression : 1f - compression;
                float q = math.saturate((down ? u : u - compression) / part);
                float pulse = down ? GaitMath.SmootherStep(q) : 1f - GaitMath.SmootherStep(q);
                float derivative = 30f * q * q * (q - 1f) * (q - 1f) / (duration * part);
                float omega = 4f / duration, e = math.exp(-omega * time);
                float j = jump.CrouchStartVelocity + omega * jump.CrouchStartOffset;
                jump.Offset = -jump.CrouchDepth * pulse + (jump.CrouchStartOffset + j * time) * e;
                jump.OffsetVelocity = (down ? -1f : 1f) * jump.CrouchDepth * derivative
                    + (jump.CrouchStartVelocity - omega * j * time) * e;
            }
            else
            {
                // Holden, "Spring-It-On": exact critically damped inertial response.
                float y = math.max(jump.Omega, 1e-3f);
                float j1 = jump.OffsetVelocity + jump.Offset * y, e = math.exp(-y * dt);
                jump.Offset = e * (jump.Offset + j1 * dt);
                jump.OffsetVelocity = e * (jump.OffsetVelocity - j1 * y * dt);
            }
            UpdateJumpArms(ref state, body, s, input);
        }

        private static void EnterFlight(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var jump = ref state.Jump;
            bool launched = jump.Phase == UHPAJumpPhase.Crouch;
            if (jump.Phase != UHPAJumpPhase.Crouch)
            {
                // A walk-off retains the current stride, without a propulsion/tuck gesture.
                jump.IsDrop = 1;
                bool moving = math.length(state.SmoothedVelocity) >= s.IdleSpeedFraction * math.sqrt(s.Gravity * body.MinimumLegReach);
                jump.Drive = moving ? (state.LeftFoot.Planted != 0 ? 1f : -1f) : 0f;
                jump.CrouchDepth = 0f;
                jump.ArmAngles = new float2(state.LastOutput.LeftHand.ShoulderRadians, state.LastOutput.RightHand.ShoulderRadians);
                jump.ArmVelocities = float2.zero;
            }
            jump.Phase = UHPAJumpPhase.Air;
            // A flight leaves the old tread sequence. Its frozen swing chords must not seed the next
            // landing's stair cadence (a single ledge otherwise became a6Hz stair at touchdown).
            state.StairEdgeValid = state.StairLastRiserValid = 0;
            state.StairTread = state.StairTreadMin = state.StairTreadMax = state.StairRise = 0f;
            state.StairSeconds = state.StairCycleAge = 0f;
            state.StairFlightEntered = 0;
            state.StairFlightStartHeight = 0f;
            state.LeftFoot.StairLead = state.RightFoot.StairLead = 0f;
            state.LeftFoot.StepToSpacing = state.RightFoot.StepToSpacing = 0f;
            jump.Seconds = input.DeltaTime;
            // The legs extend out of the crouch over the takeoff time.
            jump.Omega = 4f / math.max(s.JumpTakeoffSeconds, 1e-3f);
            jump.LastVerticalVelocity = input.VerticalVelocity;
            jump.TakeoffSpeed = math.max(0f, input.VerticalVelocity);
            jump.LeftTakeoff = state.LastOutput.LeftFoot;
            jump.RightTakeoff = state.LastOutput.RightFoot;
            jump.LeftTakeoffVelocity = jump.LeftFootVelocity;
            jump.RightTakeoffVelocity = jump.RightFootVelocity;
            // Inertialization: controllers launch the root at full speed in one frame; the pelvis keeps its
            // own velocity and the spring catches up with the root (no 40 g step at the hips).
            if (launched)
            {
                jump.Offset = state.LastOutput.PelvisOffsetInRoot.y - state.PelvisOffsetInRoot.y;
                float rest = -s.PelvisRestLowerFraction * body.MinimumLegReach;
                float baseVelocity = (rest - state.PelvisOffsetInRoot.y) * GaitMath.Response(input.DeltaTime, s.LeanResponseSeconds) / input.DeltaTime;
                jump.OffsetVelocity = jump.PelvisVelocity - baseVelocity;
            }
            jump.RootVerticalVelocity = math.dot(input.RootPosition - state.PreviousRootPosition,
                math.mul(input.RootRotation, new float3(0, 1, 0))) / input.DeltaTime;
            jump.OffsetVelocity -= jump.RootVerticalVelocity;
        }

        /// <summary>
        /// Touchdown: the pelvis keeps the impact speed and a critically damped spring stops it within the
        /// absorption depth d (0 to its peak takes 1/omega, and the peak of x = v t e^(-omega t) is
        /// v / (omega e), so omega = v / (e d)). d grows with the impact speed from JumpAbsorbMinFraction of
        /// the leg (a kerb) to JumpAbsorbMaxFraction at the configured maximum drop height for moving landings (DeVita &amp;
        /// Skelly 1992: soft landings flex the knee further; spec jump.md). Then the gait settles the feet.
        /// </summary>
        private static void Land(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var jump = ref state.Jump;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            float speed = math.max(0f, -jump.LastVerticalVelocity);
            jump.LandingSpeed = speed;
            float depth = JumpAbsorptionDepth(body, s, speed, jump.Drive != 0f || jump.IsDrop != 0);
            float height = speed * speed / (2f * s.Gravity * length);
            // Half a leg is the brief's smallest drop; a full deep landing replaces stride absorption
            // at its largest case. The blend preserves the input gait's phase, frequency and momentum.
            jump.StrideLanding = jump.Drive != 0f ? 1f - GaitMath.SmootherStep((height - s.JumpStrideLandingHeightFraction)
                / math.max(s.JumpDropMaxHeightFraction - s.JumpStrideLandingHeightFraction, 1e-3f)) : 0f;
            jump.Omega = speed > 1e-3f ? speed / (math.E * depth) : 4f / math.max(s.JumpTakeoffSeconds, 1e-3f);
            jump.OffsetVelocity = math.min(jump.OffsetVelocity, -speed);
            jump.Phase = UHPAJumpPhase.Land;
            jump.Seconds = 0f;
            // The feet land where they hang, on the ground under them, then the gait settles them.
            jump.LandedPelvis = state.PelvisOffsetInRoot.y;
            LandFoot(ref state.LeftFoot, body.LeftLeg, state, body, s, input, true);
            LandFoot(ref state.RightFoot, body.RightLeg, state, body, s, input, false);
            jump.LeftLandingRotation = state.LeftFoot.ContactRotation;
            jump.RightLandingRotation = state.RightFoot.ContactRotation;
            jump.LeftLandingNormal = state.LeftFoot.Normal;
            jump.RightLandingNormal = state.RightFoot.Normal;
            jump.LeftLanded = JumpContactFoot(state.LeftFoot.ContactPosition, body.LeftLeg, state.LeftFoot, body, s, input, s.JumpLandingToeDegrees, true);
            jump.RightLanded = JumpContactFoot(state.RightFoot.ContactPosition, body.RightLeg, state.RightFoot, body, s, input, s.JumpLandingToeDegrees, true);
            bool idle = math.length(state.SmoothedVelocity) < s.IdleSpeedFraction * math.sqrt(s.Gravity * length);
            if (idle)
            {
                state.Transition = UHPAGaitTransition.Settling;
                SettleBudget(ref state.LeftFoot, body.LeftLeg, body, s, input, true);
                SettleBudget(ref state.RightFoot, body.RightLeg, body, s, input, false);
            }
            else state.Transition = UHPAGaitTransition.Moving;
            if (!idle)
            {
                ResumeLandingSwing(ref state.LeftFoot, true, state, body, s, input);
                ResumeLandingSwing(ref state.RightFoot, false, state, body, s, input);
            }
        }

        private static void ResumeLandingSwing(ref UHPAFootGaitState foot, bool left, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            float phase = math.frac(state.Phase + (left ? 0f : .5f));
            if (phase < state.DutyFactor) return;
            float yaw = input.YawRate - (input.HasSupportTransport != 0 ? input.SupportYawRate : 0f);
            BeginSwing(ref foot, left, state, body, s, input, yaw, false);
            foot.SwingProgress = (phase - state.DutyFactor) / (1f - state.DutyFactor);
            // The preserved gait may already be late in swing. Plan only its remaining time before
            // CycleFoot freezes the target; a full-swing plan here placed the recovery foot 1.4 L away.
            Retarget(ref foot, left, state, body, s, input, yaw, false);
        }

        /// <summary>Impact-height dependent pelvis budget. The host owns gravity/trajectory; this rule
        /// maps its impact speed to the profile's small/deep absorption range (jump.md, round two).</summary>
        public static float JumpAbsorptionDepth(in UHPABodyData body, in UHPAGaitSettings s, float speed, bool movingOrDrop)
        {
            float length = math.max(body.MinimumLegReach, 1e-4f);
            float height = speed * speed / (2f * s.Gravity * length);
            float amount = movingOrDrop ? height / math.max(s.JumpDropMaxHeightFraction, 1e-3f) : math.sqrt(height);
            return length * math.lerp(s.JumpAbsorbMinFraction, s.JumpAbsorbMaxFraction, math.saturate(amount));
        }

        private static void LandFoot(ref UHPAFootGaitState foot, in UHPALimbData limb, in UHPAGaitState state,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, bool left)
        {
            float3 air = AirFoot(limb, state, body, s, input, left);
            var hit = left ? input.LeftGroundHit : input.RightGroundHit;
            float3 normal = hit.Valid != 0 ? math.normalize(hit.Normal) : input.GroundNormal;
            float3 contact = GaitMath.Project(air, hit.Valid != 0 ? hit.Point : input.GroundPoint, normal);
            foot.Planted = 1;
            foot.SwingProgress = 1f;
            foot.TargetFrozen = 0;
            foot.LandingUnsupported = 0;
            foot.ContactPosition = foot.LandingTarget = foot.LiftoffPoint = foot.LastPlantPosition = contact;
            foot.Normal = foot.LandingNormal = normal;
            foot.ContactRotation = foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, limb, normal, s);
            foot.RollRadians = 0f;
            foot.Pivot = UHPAFootPivot.Ankle;
            foot.LandingShift = foot.LandingShiftSide = 0f;
            CaptureAnchors(ref foot, input);
        }

        /// <summary>Planar ankle offset from the running-jump reference joint angles, shared with hurdle adaptation.</summary>
        public static float3 RunningJumpAnkleOffset(in UHPALimbData limb, in UHPAGaitSettings s, bool lead)
        {
            float hip = math.radians(lead ? s.JumpLeadHipDegrees : s.JumpTrailHipDegrees);
            float shin = hip - math.radians(s.JumpFlightKneeDegrees);
            return new float3(0f, -limb.UpperLength * math.cos(hip) - limb.LowerLength * math.cos(shin),
                limb.UpperLength * math.sin(hip) + limb.LowerLength * math.sin(shin));
        }

        /// <summary>
        /// Contact point of a foot in flight, in world space. Standing jump: both under the hips, lifted
        /// toward a tuck at the apex. Running jump: the driving leg forward and raised, the pushing leg
        /// trailing (profile proportions from the reference silhouettes, not calibrated mocap). Extension
        /// uses the predicted descent, with JumpPreExtendSeconds as its minimum preparation window.
        /// </summary>
        private static float3 AirFoot(in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, bool left)
        {
            ref readonly var jump = ref state.Jump;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            float extend = JumpLandingPreparation(jump, body, s, input);
            // Land captures the touchdown feet after the host has zeroed vertical velocity and time to
            // contact. Those zeros mean grounded, not the flight apex: retain the extended landing pose
            // instead of reintroducing a full tuck and running split into the landing inertialization.
            float tuck = s.JumpTuckFraction * length * JumpTuckWeight(jump, body, s, input);
            float3 c = limb.ContactReference;
            float side = left ? -1f : 1f;
            float drive = jump.Drive * side; // +1 this leg drives, -1 it pushed off
            // Split follows measured leg length, never a speed-dependent stride that could exceed reach.
            float3 local = c + new float3(0f, tuck, 0f);
            if (jump.IsDrop != 0)
                // Bring the heel under/ahead of the root during release. A neutral ankle leaves
                // half a sole behind it; at walking speed that heel stayed on the ledge until late
                // flight, then dropped abruptly when it cleared. Use measured sole geometry.
                local = c + new float3(0f, 0f, GaitMath.FootHalfLength(limb, s, body));
            else if (drive != 0f)
            {
                // Construct the two segments first: lifting two ankle goals made both IK knees drive
                // forward. The reference trail thigh must remain behind the hip, not in a bilateral tuck.
                float3 ankle = RunningJumpAnkleOffset(limb, s, drive > 0f);
                float3 hipPosition = body.HipsReference + state.PelvisOffsetInRoot + new float3(0, jump.Offset, 0)
                    + math.mul(state.PelvisRotation, limb.UpperReference - body.HipsReference);
                float3 stride = hipPosition + math.mul(state.PelvisRotation, ankle) - (limb.EndReference - c);
                local = math.lerp(c, stride, 2f * s.JumpSplitFraction * (1f - extend));
            }
            return input.RootPosition + math.mul(input.RootRotation, local);
        }

        /// <summary>Jump layer over the gait output: flight feet, pelvis spring, trunk and arms.</summary>
        private static void ApplyJump(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            ref readonly var jump = ref state.Jump;
            if (jump.Phase == UHPAJumpPhase.None) return;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            float land = 1f;
            if (jump.Phase == UHPAJumpPhase.Land && jump.LandingSpeed > 0f)
            {
                // After touchdown the gait resumes with its old phase: a foot mid-swing would jump there (418 g
                // after a running jump), and the running pelvis model drops straight to its stance low point
                // (0.11 m in a frame). Feet transfer into the gait over the time to peak absorption
                // (1 / omega), at least the takeoff time. The pelvis gets its own recovery below.
                float blend = math.max(1f / math.max(jump.Omega, 1e-3f), s.JumpTakeoffSeconds);
                land = GaitMath.SmootherStep(math.saturate(jump.Seconds / math.max(blend, 1e-3f)));
                // The running gait already compresses during stance. Adding both full drops made a
                // deep second squat; let jump absorption own the pelvis until its peak, then give it
                // back to the live gait during the spring's recovery (one to four time constants).
                float recovery = JumpRecovery(state, s);
                output.PelvisOffsetInRoot.y = math.lerp(jump.LandedPelvis + jump.Offset, output.PelvisOffsetInRoot.y, recovery);
            }
            else output.PelvisOffsetInRoot.y += jump.Offset;
            // The trunk flexes with the hips as the pelvis drops, keeping the centre of mass over the feet:
            // JumpCrouchLeanDegrees at the full crouch depth, in proportion to the drop (7 deg at a full
            // crouch looked stiff on the rendered frames).
            float drop = math.max(0f, -jump.Offset) / length;
            if (jump.Phase == UHPAJumpPhase.Air && jump.TakeoffSpeed > 0f && jump.Drive == 0f)
            {
                // A walk-off fall has no jump apex: do not introduce a tuck lean when its airborne
                // debounce expires. Folding the legs while keeping the spine upright made the apex read as a seated
                // hover. Follow the same smooth tuck envelope, using the existing crouch lean and
                // the same half-depth running style as the supported countermovement.
                float fold = s.JumpTuckFraction * JumpTuckWeight(jump, body, s, input) * (jump.Drive == 0f ? 1f : .5f);
                drop = math.max(drop, fold);
            }
            float leanWeight = jump.Phase == UHPAJumpPhase.Land ? 1f - JumpRecovery(state, s) : 1f;
            output.TorsoLeanRadians += math.radians(s.JumpCrouchLeanDegrees) * math.min(1.5f, drop / math.max(s.JumpCrouchFraction, 1e-3f)) * leanWeight;
            // Lees et al. support propulsion arm drive; exact angles remain profile style choices.
            // The springs retain continuity, then hand control back to the live gait before layer exit.
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            float armWeight = jump.Phase == UHPAJumpPhase.Land ? 1f - JumpRecovery(state, s) : 1f;
            float elbowWeight = jump.Phase == UHPAJumpPhase.Air && jump.IsDrop == 0 && jump.Drive != 0f
                ? GaitMath.SmootherStep(jump.Seconds / math.max(s.JumpTakeoffSeconds,
                    jump.TakeoffSpeed / s.Gravity * s.JumpRunPoseAscentFraction)) * (1f - JumpLandingPreparation(jump, body, s, input)) : 0f;
            float elbow = math.radians(s.JumpRunForwardElbowDegrees);
            output.LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f,
                math.lerp(output.LeftHand.ShoulderRadians, jump.ArmAngles.x, armWeight),
                math.lerp(output.LeftHand.ElbowRadians, elbow, elbowWeight * (.5f + .5f * jump.Drive)),
                input.LeftHandHeld, body.LeftArmClearance, midline);
            output.RightHand = HandOutput(body.RightArm, body.RightLeg, 1f,
                math.lerp(output.RightHand.ShoulderRadians, jump.ArmAngles.y, armWeight),
                math.lerp(output.RightHand.ElbowRadians, elbow, elbowWeight * (.5f - .5f * jump.Drive)),
                input.RightHandHeld, body.RightArmClearance, midline);
            if (land < 1f)
            {
                // Keep the captured forefoot contact while the heel settles during absorption. Blend the
                // entire rigid foot into the live stride, then enforce clearance and ankle range below.
                var left = state.LeftFoot; left.ContactRotation = jump.LeftLandingRotation; left.Normal = jump.LeftLandingNormal;
                var right = state.RightFoot; right.ContactRotation = jump.RightLandingRotation; right.Normal = jump.RightLandingNormal;
                output.LeftFoot = BlendFoot(JumpContactFoot(jump.LeftLanded.ContactPosition, body.LeftLeg,
                    left, body, s, input, s.JumpLandingToeDegrees * (1f - land), true), output.LeftFoot, land);
                output.RightFoot = BlendFoot(JumpContactFoot(jump.RightLanded.ContactPosition, body.RightLeg,
                    right, body, s, input, s.JumpLandingToeDegrees * (1f - land), true), output.RightFoot, land);
            }
            if (jump.Phase == UHPAJumpPhase.Air)
            {
                // The root's ascent time is the available leg-transfer window. A fixed .12-second
                // release forced the running split into a much shorter interval (92 g in the film).
                float release = math.max(s.JumpTakeoffSeconds, jump.TakeoffSpeed / s.Gravity
                    * (jump.Drive != 0f ? s.JumpRunPoseAscentFraction : 1f));
                float w = GaitMath.SmootherStep(jump.Seconds / math.max(release, 1e-3f));
                var left = jump.LeftTakeoff; var right = jump.RightTakeoff;
                left.Position += jump.LeftTakeoffVelocity * jump.Seconds;
                left.ContactPosition += jump.LeftTakeoffVelocity * jump.Seconds;
                right.Position += jump.RightTakeoffVelocity * jump.Seconds;
                right.ContactPosition += jump.RightTakeoffVelocity * jump.Seconds;
                output.LeftFoot = BlendFoot(left, AirFootOutput(body.LeftLeg, state, body, s, input, true), w);
                output.RightFoot = BlendFoot(right, AirFootOutput(body.RightLeg, state, body, s, input, false), w);
            }
            else if (jump.Phase == UHPAJumpPhase.Crouch || (jump.Phase == UHPAJumpPhase.Land && jump.LandingSpeed <= 0f))
            {
                float compression = jump.Drive == 0f ? s.JumpCompressionFraction : s.JumpRunningCompressionFraction;
                float propulsion = GaitMath.SmootherStep((jump.Seconds / math.max(s.JumpTakeoffSeconds, 1e-3f) - compression) / (1f - compression));
                if (jump.Phase == UHPAJumpPhase.Land) propulsion = 1f - GaitMath.SmootherStep(jump.Seconds * jump.Omega / 4f);
                float preparation = jump.Drive == 0f ? s.JumpStandingPreparationSeconds : s.JumpRunningPreparationSeconds;
                float toe = math.radians(s.RunToeDegrees) * math.saturate(s.JumpTakeoffSeconds / preparation) * propulsion;
                // The support foot pushes through its measured toes; the other running foot keeps its stride.
                if (jump.Drive >= 0f) output.LeftFoot = PitchJumpFoot(output.LeftFoot, body.LeftLeg, state.LeftFoot, body, s, input, toe);
                if (jump.Drive <= 0f) output.RightFoot = PitchJumpFoot(output.RightFoot, body.RightLeg, state.RightFoot, body, s, input, toe);
                if (jump.Phase == UHPAJumpPhase.Crouch)
                {
                    // Toe rise is part of propulsion, not extra knee compression. Lift the pelvis to
                    // extend the supporting chain over its measured toe pivot; capture this pose and
                    // velocity at launch so the flight spring does not discard the supported extension.
                    float left = ExtendedJumpPelvis(output.LeftFoot, body.LeftLeg, body, s, input, output);
                    float right = ExtendedJumpPelvis(output.RightFoot, body.RightLeg, body, s, input, output);
                    // The live cadence can exchange support during the short preparation. Neither
                    // chain may be stretched past reach to follow the originally selected drive leg.
                    float extended = math.min(left, right);
                    output.PelvisOffsetInRoot.y = math.lerp(output.PelvisOffsetInRoot.y, math.max(output.PelvisOffsetInRoot.y, extended), propulsion);
                }
            }
            output.LeftFoot = BoundJumpFoot(output.LeftFoot, body.LeftLeg, state.LeftFoot, body, s, input, output);
            output.RightFoot = BoundJumpFoot(output.RightFoot, body.RightLeg, state.RightFoot, body, s, input, output);
        }

        private static float ExtendedJumpPelvis(in UHPAFootGaitOutput foot, in UHPALimbData leg,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, in UHPAGaitOutput output)
        {
            float3 ankle = math.mul(math.inverse(input.RootRotation), foot.Position - input.RootPosition);
            float3 hip = body.HipsReference + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference);
            float2 horizontal = ankle.xz - hip.xz - output.PelvisOffsetInRoot.xz;
            float reach = leg.Reach * s.LegExtensionLimit;
            return ankle.y + math.sqrt(math.max(0f, reach * reach - math.lengthsq(horizontal))) - hip.y;
        }

        private static float JumpRecovery(in UHPAGaitState state, in UHPAGaitSettings s)
        {
            ref readonly var jump = ref state.Jump;
            float peak = 1f / math.max(jump.Omega, 1e-3f);
            float step = .5f / math.max(state.Frequency, s.WalkFrequencyMin);
            float end = math.lerp(4f * peak, math.max(step, peak + s.JumpTakeoffSeconds), jump.StrideLanding);
            return GaitMath.SmootherStep((jump.Seconds - peak) / math.max(end - peak, 1e-3f));
        }

        private static void CaptureJumpFootVelocity(ref UHPAGaitState state, in UHPAGaitInput input, in UHPAGaitOutput output)
        {
            // A running swing foot can move much faster than the root. Holding only its last position
            // discarded that velocity on launch (44g at 60Hz, 87g at 120Hz). The release blend starts
            // from its moving tangent, with zero blend derivative at both ends.
            state.Jump.LeftFootVelocity = (output.LeftFoot.Position - state.LastOutput.LeftFoot.Position) / math.max(input.DeltaTime, 1e-4f);
            state.Jump.RightFootVelocity = (output.RightFoot.Position - state.LastOutput.RightFoot.Position) / math.max(input.DeltaTime, 1e-4f);
            state.Jump.PelvisVelocity = (output.PelvisOffsetInRoot.y - state.LastOutput.PelvisOffsetInRoot.y) / math.max(input.DeltaTime, 1e-4f);
        }

        private static UHPAFootGaitOutput JumpContactFoot(float3 contact, in UHPALimbData limb,
            in UHPAFootGaitState foot, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float pitchDegrees, bool anchored = false)
        {
            float3 normal = math.normalizesafe(foot.Normal, input.GroundNormal);
            var pose = new UHPAFootGaitState
            {
                ContactPosition = contact, ContactRotation = anchored ? foot.ContactRotation : GaitMath.FootRotation(input.RootRotation, limb, normal, s),
                Normal = normal, Pivots = foot.Pivots, Planted = 1,
                Pivot = UHPAFootPivot.Toe, RollRadians = -math.radians(pitchDegrees)
            };
            return FootOutput(pose, limb, body, s);
        }

        private static UHPAFootGaitOutput PitchJumpFoot(UHPAFootGaitOutput foot, in UHPALimbData limb,
            in UHPAFootGaitState state, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float pitch)
        {
            quaternion surface = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
            float3 toe = state.Pivots.HasValue != 0
                ? state.Pivots.ToeOffsetInRoot + limb.ContactReference - limb.EndReference
                : FootClearance.SoleOffset(limb, s.FootLengthHeightFraction * body.Height, 1);
            float3 pivot = foot.Position + math.mul(surface, toe);
            quaternion roll = quaternion.AxisAngle(math.mul(surface, new float3(1, 0, 0)), pitch);
            foot.Position = pivot + math.mul(roll, foot.Position - pivot);
            foot.Rotation = math.mul(roll, foot.Rotation);
            return foot;
        }

        private static UHPAFootGaitOutput BoundJumpFoot(UHPAFootGaitOutput foot, in UHPALimbData limb,
            in UHPAFootGaitState state, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, in UHPAGaitOutput output)
        {
            quaternion inverse = math.inverse(input.RootRotation);
            float3 hip = body.HipsReference + output.PelvisOffsetInRoot + math.mul(output.PelvisRotation, limb.UpperReference - body.HipsReference);
            if (foot.Planted == 0)
            {
                // Do not ask IK for an unreachable hanging leg and then suddenly re-enter its sphere.
                // Keeping the small existing extension reserve also avoids the straight-knee singularity.
                float3 worldHip = input.RootPosition + math.mul(input.RootRotation, hip);
                float3 delta = foot.Position - worldHip;
                float distance = math.length(delta), reach = limb.Reach * s.LegExtensionLimit;
                if (distance > reach)
                {
                    float3 correction = delta * (reach / distance - 1f);
                    foot.Position += correction;
                    foot.ContactPosition += correction;
                }
            }
            var hit = limb.UpperRole == body.LeftLeg.UpperRole ? input.LeftGroundHit : input.RightGroundHit;
            float3 plane = hit.Valid != 0 ? hit.Point : input.GroundPoint;
            float3 normal = hit.Valid != 0 ? math.normalizesafe(hit.Normal, input.GroundNormal) : input.GroundNormal;
            // Clearance changes the shin angle too. Solve clearance and ankle range together, including
            // a free foot whose pitched toe reaches the floor during the last airborne sample.
            for (int i = 0; i < 8; i++)
            {
                foot.Position = LiftJumpSole(foot, limb, body, s, input, plane, normal);
                float3 ankle = math.mul(inverse, foot.Position - input.RootPosition);
                // Match the posed hinge used by the animation job. The bind-space bend estimate was
                // about2.4 degrees optimistic on the mannequin's deep landing with pelvic rotation.
                float excess = GaitMath.AnkleDorsiflexion(limb, hip, ankle, math.mul(inverse, foot.Rotation),
                    MantleCycle.KneeBend(limb, ankle - hip, output.PelvisRotation)) - math.radians(s.AnkleDorsiflexionDegrees);
                if (excess <= 1e-4f) break;
                if (foot.Planted != 0) foot = PitchJumpFoot(foot, limb, state, body, s, input, excess);
                else
                {
                    // An airborne toe is not a support pivot. Rotating about it raised the ankle,
                    // increased knee flexion, then demanded yet more pitch: a 45g correction burst.
                    quaternion surface = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
                    foot.Rotation = math.mul(quaternion.AxisAngle(math.mul(surface, new float3(1, 0, 0)), excess), foot.Rotation);
                }
            }
            foot.Position = LiftJumpSole(foot, limb, body, s, input, plane, normal);
            return foot;
        }

        private static float3 LiftJumpSole(in UHPAFootGaitOutput foot, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input, float3 plane, float3 normal)
        {
            float3 position = FootClearance.Lift(foot.Position, foot.Rotation, limb,
                s.FootLengthHeightFraction * body.Height, plane, normal, 0f);
            bool left = limb.UpperRole == body.LeftLeg.UpperRole;
            quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
            for (int k = 0; k < 4; k++)
            {
                var hit = k == 0 ? (left ? input.LeftHeelHit : input.RightHeelHit)
                    : k == 1 ? (left ? input.LeftToeHit : input.RightToeHit)
                    : k == 2 ? (left ? input.LeftInnerHit : input.RightInnerHit)
                    : (left ? input.LeftOuterHit : input.RightOuterHit);
                float3 point = position + math.mul(sole, FootClearance.SoleOffset(limb, s.FootLengthHeightFraction * body.Height, k));
                if (hit.Valid == 0 || math.distance(point.xz, hit.Point.xz) > GaitMath.FootHalfLength(limb, s, body)) continue;
                float penetration = math.dot(hit.Point - point, hit.Normal);
                if (penetration > 0f) position += penetration * hit.Normal;
            }
            return position;
        }

        private static float JumpTuckWeight(in UHPAJumpState jump, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            float speed = jump.TakeoffSpeed > 0f ? jump.TakeoffSpeed : math.sqrt(s.Gravity * body.MinimumLegReach);
            // Zero slope at launch allows extension first; a squared velocity envelope has no apex
            // cusp. Predicted descent then unfolds both the legs and trunk before contact.
            float apex = 1f - math.saturate(input.VerticalVelocity * input.VerticalVelocity / math.max(speed * speed, 1e-4f));
            return apex * apex * (1f - JumpLandingPreparation(jump, body, s, input));
        }

        private static float JumpLandingPreparation(in UHPAJumpState jump, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            if (jump.Phase == UHPAJumpPhase.Land) return 1f;
            if (input.LandingSeconds > 0f)
            {
                float duration = jump.Drive != 0f || jump.IsDrop != 0 ? s.JumpPreExtendSeconds
                    : math.max(s.JumpPreExtendSeconds, jump.TakeoffSpeed / s.Gravity);
                return GaitMath.SmootherStep(1f - input.LandingSeconds / math.max(duration, 1e-3f));
            }
            // Zero ETA means unknown, not contact. With no prediction, descent speed provides a
            // continuous fallback starting at zero at the apex, also for a walk-off with no takeoff speed.
            float down = math.max(0f, -input.VerticalVelocity);
            float speedSquared = math.max(jump.TakeoffSpeed * jump.TakeoffSpeed, s.Gravity * body.MinimumLegReach);
            return GaitMath.SmootherStep(down * down / math.max(speedSquared, 1e-4f));
        }

        private static void UpdateJumpArms(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            ref var jump = ref state.Jump;
            if (jump.Phase == UHPAJumpPhase.None) return;
            float up = math.radians(s.JumpArmForwardDegrees), back = -math.radians(s.JumpArmBackDegrees);
            // Contralateral running drive; standing arms sweep down after propulsion. Neither style
            // performs a second overhead drive while descending.
            float2 gait = new float2(state.LeftArmRadians, state.RightArmRadians);
            float2 launch = jump.Drive == 0f ? new float2(up)
                : math.lerp(new float2(back), new float2(math.radians(s.JumpRunArmDegrees)), new float2(.5f + .5f * jump.Drive, .5f - .5f * jump.Drive));
            float2 target;
            if (jump.Phase == UHPAJumpPhase.Crouch)
            {
                float compression = jump.Drive == 0f ? s.JumpCompressionFraction : s.JumpRunningCompressionFraction;
                float t = jump.Seconds / math.max(s.JumpTakeoffSeconds, 1e-3f);
                target = math.lerp(jump.Drive == 0f ? new float2(back) : gait, launch, GaitMath.SmootherStep((t - compression) / (1f - compression)));
            }
            else if (jump.Phase == UHPAJumpPhase.Air)
            {
                float ascent = 1f - math.saturate(input.VerticalVelocity / math.max(jump.TakeoffSpeed, 1e-3f));
                float prepare = JumpLandingPreparation(jump, body, s, input);
                target = math.lerp(launch, gait, prepare);
                if (jump.IsDrop != 0) target = gait;
                if (jump.Drive == 0f && jump.TakeoffSpeed > 0f)
                {
                    target = new float2(math.lerp(math.lerp(up, back, GaitMath.SmootherStep(ascent)), 0f, prepare));
                }
            }
            else
            {
                float recovery = JumpRecovery(state, s);
                float balance = GaitMath.SmootherStep(jump.Seconds * jump.Omega);
                target = math.lerp(new float2(.5f * up * balance), gait, math.max(recovery, jump.StrideLanding));
                if (jump.LandingSpeed <= 0f) target = new float2(state.LeftArmRadians, state.RightArmRadians);
            }
            // Preserve angle and angular velocity across every phase boundary. The response uses the
            // existing controller delay, so no new arbitrary arm time constant is needed.
            float omega = 4f / math.max(s.JumpTakeoffSeconds, input.DeltaTime);
            float2 j0 = jump.ArmAngles - target, j1 = jump.ArmVelocities + j0 * omega;
            float e = math.exp(-omega * input.DeltaTime);
            jump.ArmAngles = e * (j0 + j1 * input.DeltaTime) + target;
            jump.ArmVelocities = e * (jump.ArmVelocities - j1 * omega * input.DeltaTime);
        }

        private static UHPAFootGaitOutput BlendFoot(in UHPAFootGaitOutput from, in UHPAFootGaitOutput to, float w,
            bool rotation = true)
        {
            var result = w >= 1f ? to : from;
            result.Planted = to.Planted;
            result.Weight = to.Weight;
            result.Position = math.lerp(from.Position, to.Position, w);
            result.ContactPosition = math.lerp(from.ContactPosition, to.ContactPosition, w);
            result.Rotation = rotation ? math.slerp(from.Rotation, to.Rotation, w) : to.Rotation;
            return result;
        }

        private static UHPAFootGaitOutput AirFootOutput(in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, bool left)
        {
            float3 contact = AirFoot(limb, state, body, s, input, left);
            float ascent = math.max(s.JumpTakeoffSeconds, state.Jump.TakeoffSpeed / s.Gravity);
            float push = state.Jump.TakeoffSpeed > 0f ? 1f - GaitMath.SmootherStep(state.Jump.Seconds / math.max(ascent, 1e-3f)) : 0f;
            float landing = JumpLandingPreparation(state.Jump, body, s, input);
            float pitch = state.Jump.Phase == UHPAJumpPhase.Land ? s.JumpLandingToeDegrees
                : s.RunToeDegrees * push + s.JumpLandingToeDegrees * landing;
            var result = JumpContactFoot(contact, limb, left ? state.LeftFoot : state.RightFoot, body, s, input, pitch);
            result.Planted = 0;
            return result;
        }
    }
}
