using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Gait
{
    /// <summary>Jump layer phase (docs/uhpa/specs/jump.md).</summary>
    public enum UHPAJumpPhase : byte { None, Crouch, Air, Land }

    /// <summary>
    /// Jump layer state. The controller performs the jump (root, gravity, trajectory); this layer animates
    /// the body over the gait: crouch before takeoff, tucked flight, extended legs before touchdown, and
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
            bool fell = jump.UngroundedSeconds > fallFloor;
            switch (jump.Phase)
            {
                case UHPAJumpPhase.None:
                    if (input.JumpRequested != 0)
                    {
                        // Countermovement to a knee near 90 deg (Sanchez-Sixto et al. 2018: self-selected depth);
                        // a running takeoff from one foot keeps less of it (hypothesis: half).
                        bool running = state.Mode == UHPAGaitMode.Run
                            || math.length(state.SmoothedVelocity) >= s.IdleSpeedFraction * math.sqrt(s.Gravity * length) * 4f;
                        jump.Drive = running ? (state.LeftFoot.Planted != 0 ? 1f : -1f) : 0f;
                        jump.CrouchDepth = s.JumpCrouchFraction * length * (running ? .5f : 1f);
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
                        jump.Phase = UHPAJumpPhase.Land;
                        jump.Seconds = 0f;
                    }
                    break;
                case UHPAJumpPhase.Air:
                    // The impact speed is the last airborne vertical velocity: on the touchdown frame the
                    // host already reports the root at rest.
                    if (airborne) jump.LastVerticalVelocity = input.VerticalVelocity;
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
            float compression = jump.Drive == 0f ? s.JumpCompressionFraction : s.JumpRunningCompressionFraction;
            float target = jump.Phase == UHPAJumpPhase.Crouch
                && jump.Seconds < compression * s.JumpTakeoffSeconds ? -jump.CrouchDepth : 0f;
            // Holden, "Spring-It-On": exact critically damped step toward the target.
            float y = math.max(jump.Omega, 1e-3f);
            float j0 = jump.Offset - target, j1 = jump.OffsetVelocity + j0 * y, e = math.exp(-y * dt);
            jump.Offset = e * (j0 + j1 * dt) + target;
            jump.OffsetVelocity = e * (jump.OffsetVelocity - j1 * y * dt);
            UpdateJumpArms(ref state, body, s, input);
        }

        private static void EnterFlight(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var jump = ref state.Jump;
            if (jump.Phase == UHPAJumpPhase.None)
            {
                // Walked off a ledge: no takeoff, legs keep the gait's sides.
                jump.Drive = 0f;
                jump.CrouchDepth = 0f;
                jump.ArmAngles = new float2(state.LastOutput.LeftHand.ShoulderRadians, state.LastOutput.RightHand.ShoulderRadians);
                jump.ArmVelocities = float2.zero;
            }
            jump.Phase = UHPAJumpPhase.Air;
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
            jump.OffsetVelocity -= math.max(0f, input.VerticalVelocity);
        }

        /// <summary>
        /// Touchdown: the pelvis keeps the impact speed and a critically damped spring stops it within the
        /// absorption depth d (0 to its peak takes 1/omega, and the peak of x = v t e^(-omega t) is
        /// v / (omega e), so omega = v / (e d)). d grows with the impact speed from JumpAbsorbMinFraction of
        /// the leg (a kerb) to JumpAbsorbMaxFraction at the speed of a fall from one leg length (DeVita &amp;
        /// Skelly 1992: soft landings flex the knee further; spec jump.md). Then the gait settles the feet.
        /// </summary>
        private static void Land(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            ref var jump = ref state.Jump;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            float speed = math.max(0f, -jump.LastVerticalVelocity);
            jump.LandingSpeed = speed;
            float depth = length * math.lerp(s.JumpAbsorbMinFraction, s.JumpAbsorbMaxFraction,
                math.saturate(speed / math.sqrt(2f * s.Gravity * length)));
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
            foot.ContactPosition = foot.LandingTarget = foot.LiftoffPoint = foot.LastPlantPosition = contact;
            foot.Normal = foot.LandingNormal = normal;
            foot.ContactRotation = foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, limb, normal, s);
            foot.RollRadians = 0f;
            foot.Pivot = UHPAFootPivot.Ankle;
            foot.LandingShift = foot.LandingShiftSide = 0f;
            CaptureAnchors(ref foot, input);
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
            float reach = s.JumpSplitFraction * length * (1f - extend);
            float3 local = c + new float3(0f, tuck * (drive > 0f ? 2f : 1f), drive * reach);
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
                float recovery = GaitMath.SmootherStep((jump.Seconds * jump.Omega - 1f) / 3f);
                output.PelvisOffsetInRoot.y = math.lerp(jump.LandedPelvis + jump.Offset, output.PelvisOffsetInRoot.y, recovery);
            }
            else output.PelvisOffsetInRoot.y += jump.Offset;
            // The trunk flexes with the hips as the pelvis drops, keeping the centre of mass over the feet:
            // JumpCrouchLeanDegrees at the full crouch depth, in proportion to the drop (7 deg at a full
            // crouch looked stiff on the rendered frames).
            float drop = math.max(0f, -jump.Offset) / length;
            if (jump.Phase == UHPAJumpPhase.Air && jump.TakeoffSpeed > 0f)
            {
                // A walk-off fall has no jump apex: do not introduce a tuck lean when its airborne
                // debounce expires. Folding the legs while keeping the spine upright made the apex read as a seated
                // hover. Follow the same smooth tuck envelope, using the existing crouch lean and
                // the same half-depth running style as the supported countermovement.
                float fold = s.JumpTuckFraction * JumpTuckWeight(jump, body, s, input) * (jump.Drive == 0f ? 1f : .5f);
                drop = math.max(drop, fold);
            }
            output.TorsoLeanRadians += math.radians(s.JumpCrouchLeanDegrees) * math.min(1.5f, drop / math.max(s.JumpCrouchFraction, 1e-3f));
            // Lees et al. support propulsion arm drive; exact angles remain profile style choices.
            // The springs retain continuity, then hand control back to the live gait before layer exit.
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            float armWeight = jump.Phase == UHPAJumpPhase.Land ? 1f - GaitMath.SmootherStep(jump.Seconds * jump.Omega / 4f) : 1f;
            output.LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f,
                math.lerp(output.LeftHand.ShoulderRadians, jump.ArmAngles.x, armWeight), output.LeftHand.ElbowRadians,
                input.LeftHandHeld, body.LeftArmClearance, midline);
            output.RightHand = HandOutput(body.RightArm, body.RightLeg, 1f,
                math.lerp(output.RightHand.ShoulderRadians, jump.ArmAngles.y, armWeight), output.RightHand.ElbowRadians,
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
                float release = math.max(s.JumpTakeoffSeconds, jump.TakeoffSpeed / s.Gravity);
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
                // The support foot pushes through its measured toes; the other running foot keeps its stride.
                if (jump.Drive >= 0f) output.LeftFoot = PitchJumpFoot(output.LeftFoot, body.LeftLeg, state.LeftFoot, body, s, input, math.radians(s.RunToeDegrees) * propulsion);
                if (jump.Drive <= 0f) output.RightFoot = PitchJumpFoot(output.RightFoot, body.RightLeg, state.RightFoot, body, s, input, math.radians(s.RunToeDegrees) * propulsion);
            }
            output.LeftFoot = BoundJumpFoot(output.LeftFoot, body.LeftLeg, state.LeftFoot, body, s, input, output);
            output.RightFoot = BoundJumpFoot(output.RightFoot, body.RightLeg, state.RightFoot, body, s, input, output);
        }

        private static void CaptureJumpFootVelocity(ref UHPAGaitState state, in UHPAGaitInput input, in UHPAGaitOutput output)
        {
            // A running swing foot can move much faster than the root. Holding only its last position
            // discarded that velocity on launch (44g at 60Hz, 87g at 120Hz). The release blend starts
            // from its moving tangent, with zero blend derivative at both ends.
            state.Jump.LeftFootVelocity = (output.LeftFoot.Position - state.LastOutput.LeftFoot.Position) / math.max(input.DeltaTime, 1e-4f);
            state.Jump.RightFootVelocity = (output.RightFoot.Position - state.LastOutput.RightFoot.Position) / math.max(input.DeltaTime, 1e-4f);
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
                foot.Position = FootClearance.Lift(foot.Position, foot.Rotation, limb, s.FootLengthHeightFraction * body.Height, plane, normal, 0f);
                float excess = GaitMath.AnkleDorsiflexion(limb, hip, math.mul(inverse, foot.Position - input.RootPosition),
                    math.mul(inverse, foot.Rotation)) - math.radians(s.AnkleDorsiflexionDegrees);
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
            foot.Position = FootClearance.Lift(foot.Position, foot.Rotation, limb, s.FootLengthHeightFraction * body.Height,
                plane, normal, 0f);
            return foot;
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
                float duration = math.max(s.JumpPreExtendSeconds, jump.TakeoffSpeed / s.Gravity);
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
            // Contralateral drive: the arm opposite the lifted knee rises. Both arms converge toward
            // forward balance by the apex, and never perform a second overhead drive while descending.
            float2 launch = jump.Drive == 0f ? new float2(up)
                : math.lerp(new float2(back), new float2(up), new float2(.5f + .5f * jump.Drive, .5f - .5f * jump.Drive));
            float2 target;
            if (jump.Phase == UHPAJumpPhase.Crouch)
            {
                float compression = jump.Drive == 0f ? s.JumpCompressionFraction : s.JumpRunningCompressionFraction;
                float t = jump.Seconds / math.max(s.JumpTakeoffSeconds, 1e-3f);
                target = math.lerp(new float2(back), launch, GaitMath.SmootherStep((t - compression) / (1f - compression)));
            }
            else if (jump.Phase == UHPAJumpPhase.Air)
            {
                float ascent = 1f - math.saturate(input.VerticalVelocity / math.max(jump.TakeoffSpeed, 1e-3f));
                target = math.lerp(launch, new float2(.5f * up), GaitMath.SmootherStep(ascent));
                if (jump.Drive == 0f && jump.TakeoffSpeed > 0f)
                {
                    float prepare = JumpLandingPreparation(jump, body, s, input);
                    target = new float2(math.lerp(math.lerp(up, back, GaitMath.SmootherStep(ascent)), .5f * up, prepare));
                }
            }
            else
            {
                float recovery = GaitMath.SmootherStep(jump.Seconds * jump.Omega / 4f);
                target = math.lerp(new float2(.5f * up), new float2(state.LeftArmRadians, state.RightArmRadians), recovery);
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
