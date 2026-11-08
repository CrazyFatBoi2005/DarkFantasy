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
        /// <summary>Time the host has reported the body airborne without a jump (s).</summary>
        public float UngroundedSeconds;
        /// <summary>Foot outputs at touchdown, blended into the gait's over the absorption.</summary>
        public UHPAFootGaitOutput LeftLanded, RightLanded;
        /// <summary>The gait's pelvis height at touchdown (root space), blended into the gait's own.</summary>
        public float LandedPelvis;
        /// <summary>Touchdown foot pose minus the gait's on the first landing frame, decayed over the
        /// absorption (translation inertialization; captured once).</summary>
        public float3 LeftLandOffset, RightLandOffset;
        public byte LandOffsetCaptured;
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
                    if (input.JumpRequested != 0 && !airborne)
                    {
                        // Countermovement to a knee near 90 deg (Sanchez-Sixto et al. 2018: self-selected depth);
                        // a running takeoff from one foot keeps less of it (hypothesis: half).
                        bool running = state.Mode == UHPAGaitMode.Run
                            || math.length(state.SmoothedVelocity) >= s.IdleSpeedFraction * math.sqrt(s.Gravity * length) * 4f;
                        jump.Drive = running ? (state.LeftFoot.Planted != 0 ? 1f : -1f) : 0f;
                        jump.CrouchDepth = s.JumpCrouchFraction * length * (running ? .5f : 1f);
                        jump.Phase = UHPAJumpPhase.Crouch;
                        jump.Seconds = 0f;
                        // A critically damped spring is 91 % of the way after 4 / omega: the crouch is nearly
                        // complete when the controller takes off.
                        jump.Omega = 4f / math.max(s.JumpTakeoffSeconds, 1e-3f);
                    }
                    else if (fell) EnterFlight(ref state, body, s, input);
                    break;
                case UHPAJumpPhase.Crouch:
                    if (airborne) EnterFlight(ref state, body, s, input);
                    else if (jump.Seconds > 2f * math.max(s.JumpTakeoffSeconds, dt)) jump.Phase = UHPAJumpPhase.Land;
                    break;
                case UHPAJumpPhase.Air:
                    // The impact speed is the last airborne vertical velocity: on the touchdown frame the
                    // host already reports the root at rest.
                    if (airborne) jump.LastVerticalVelocity = input.VerticalVelocity;
                    else if (reported) Land(ref state, body, s, input);
                    break;
                case UHPAJumpPhase.Land:
                    if (fell) EnterFlight(ref state, body, s, input);
                    else if (math.abs(jump.Offset) < 1e-3f * length && math.abs(jump.OffsetVelocity) < 1e-2f * math.sqrt(s.Gravity * length))
                        jump.Phase = UHPAJumpPhase.None;
                    break;
            }
            float target = jump.Phase == UHPAJumpPhase.Crouch ? -jump.CrouchDepth : 0f;
            // Holden, "Spring-It-On": exact critically damped step toward the target.
            float y = math.max(jump.Omega, 1e-3f);
            float j0 = jump.Offset - target, j1 = jump.OffsetVelocity + j0 * y, e = math.exp(-y * dt);
            jump.Offset = e * (j0 + j1 * dt) + target;
            jump.OffsetVelocity = e * (jump.OffsetVelocity - j1 * y * dt);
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
            }
            jump.Phase = UHPAJumpPhase.Air;
            jump.Seconds = 0f;
            // The legs extend out of the crouch over the takeoff time.
            jump.Omega = 4f / math.max(s.JumpTakeoffSeconds, 1e-3f);
            jump.LastVerticalVelocity = input.VerticalVelocity;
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
            jump.LandOffsetCaptured = 0;
            jump.LeftLanded = AirFootOutput(body.LeftLeg, state, body, s, input, true);
            jump.RightLanded = AirFootOutput(body.RightLeg, state, body, s, input, false);
            LandFoot(ref state.LeftFoot, body.LeftLeg, state, body, s, input, true);
            LandFoot(ref state.RightFoot, body.RightLeg, state, body, s, input, false);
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
        /// toward a tuck at the apex (JumpTuckFraction of the leg; hypothesis). Running jump: the driving leg
        /// forward and raised, the pushing leg trailing, a quarter leg length each way (hypothesis). In the last
        /// JumpPreExtendSeconds before the host's predicted touchdown the legs straighten under the hips
        /// (knee 14-25 deg at contact; biplane fluoroscopy, PubMed 21509113).
        /// </summary>
        private static float3 AirFoot(in UHPALimbData limb, in UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings s, in UHPAGaitInput input, bool left)
        {
            ref readonly var jump = ref state.Jump;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            float apex = 1f - math.saturate(math.abs(input.VerticalVelocity) / math.sqrt(s.Gravity * length));
            float extend = input.LandingSeconds > 0f
                ? math.saturate(1f - input.LandingSeconds / math.max(s.JumpPreExtendSeconds, 1e-3f)) : 0f;
            if (input.VerticalVelocity < 0f && input.LandingSeconds <= 0f) extend = 1f - apex;
            float tuck = s.JumpTuckFraction * length * apex * (1f - extend);
            float3 c = limb.ContactReference;
            float side = left ? -1f : 1f;
            float drive = jump.Drive * side; // +1 this leg drives, -1 it pushed off
            // A quarter of the leg each way (hypothesis). A quarter of the running stride split the feet
            // 1.2-1.5 m at touchdown, and the leg reach then dropped the pelvis in one frame (40 g).
            float reach = .25f * length * (1f - extend);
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
                // (0.11 m in a frame). Feet and pelvis move from their touchdown pose into the gait's over the
                // time to peak absorption (1 / omega), at least the takeoff time.
                float blend = math.max(1f / math.max(jump.Omega, 1e-3f), s.JumpTakeoffSeconds);
                land = GaitMath.SmootherStep(math.saturate(jump.Seconds / math.max(blend, 1e-3f)));
                output.PelvisOffsetInRoot.y = math.lerp(jump.LandedPelvis, output.PelvisOffsetInRoot.y, land);
            }
            output.PelvisOffsetInRoot.y += jump.Offset;
            // The trunk flexes with the hips as the pelvis drops, keeping the centre of mass over the feet:
            // JumpCrouchLeanDegrees at the full crouch depth, in proportion to the drop (7 deg at a full
            // crouch looked stiff on the rendered frames).
            float drop = math.max(0f, -jump.Offset) / length;
            output.TorsoLeanRadians += math.radians(s.JumpCrouchLeanDegrees) * math.min(1.5f, drop / math.max(s.JumpCrouchFraction, 1e-3f));
            // Arms back through the crouch, forward and up through takeoff and flight (Lees et al. 2004:
            // the arm swing adds 10-15 % of jump height); angles are hypotheses (profile).
            // In flight the arms swing up to JumpArmForwardDegrees over the takeoff time, then ease to half by
            // the apex and stay forward for balance through the landing.
            float up = math.radians(s.JumpArmForwardDegrees);
            float flight = GaitMath.SmootherStep(math.saturate(jump.Seconds / math.max(s.JumpTakeoffSeconds, 1e-3f)));
            float apex = math.saturate(math.abs(input.VerticalVelocity) / math.sqrt(s.Gravity * length));
            float arms = jump.Phase == UHPAJumpPhase.Crouch ? -math.radians(s.JumpArmBackDegrees) * math.saturate(drop / math.max(s.JumpCrouchFraction, 1e-3f))
                : jump.Phase == UHPAJumpPhase.Air ? math.lerp(-math.radians(s.JumpArmBackDegrees), up * math.lerp(.5f, 1f, apex), flight)
                : .5f * up * math.saturate(drop / math.max(s.JumpAbsorbMaxFraction, 1e-3f));
            float midline = (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x) * .5f;
            output.LeftHand = HandOutput(body.LeftArm, body.LeftLeg, -1f, arms, output.LeftHand.ElbowRadians,
                input.LeftHandHeld, body.LeftArmClearance, midline);
            output.RightHand = HandOutput(body.RightArm, body.RightLeg, 1f, arms, output.RightHand.ElbowRadians,
                input.RightHandHeld, body.RightArmClearance, midline);
            if (land < 1f)
            {
                // Translation inertialization: the gap between the touchdown pose and the gait's, taken on the
                // first landing frame, fades out; the foot moves rigidly, so the gait's roll pivot and the heel
                // rise of the ankle limit keep working (blending toward the flat touchdown pose took the ankle
                // to 59 deg; mixing positions and rotations put the toe 0.02 L into the floor).
                if (state.Jump.LandOffsetCaptured == 0)
                {
                    state.Jump.LeftLandOffset = jump.LeftLanded.Position - output.LeftFoot.Position;
                    state.Jump.RightLandOffset = jump.RightLanded.Position - output.RightFoot.Position;
                    state.Jump.LandOffsetCaptured = 1;
                }
                float fade = 1f - land;
                output.LeftFoot.Position += jump.LeftLandOffset * fade;
                output.LeftFoot.ContactPosition += jump.LeftLandOffset * fade;
                output.RightFoot.Position += jump.RightLandOffset * fade;
                output.RightFoot.ContactPosition += jump.RightLandOffset * fade;
            }
            if (jump.Phase != UHPAJumpPhase.Air) return;
            // The feet leave their contacts over the takeoff time instead of snapping to the flight pose
            // (418 g at the foot without it).
            float w = GaitMath.SmootherStep(math.saturate(jump.Seconds / math.max(s.JumpTakeoffSeconds, 1e-3f)));
            output.LeftFoot = BlendFoot(output.LeftFoot, AirFootOutput(body.LeftLeg, state, body, s, input, true), w);
            output.RightFoot = BlendFoot(output.RightFoot, AirFootOutput(body.RightLeg, state, body, s, input, false), w);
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
            quaternion rotation = math.mul(input.RootRotation, limb.EndRotationInRoot);
            float3 ankle = contact + math.mul(input.RootRotation, limb.EndReference - limb.ContactReference);
            return new UHPAFootGaitOutput { Position = ankle, Rotation = rotation, ContactPosition = contact, Planted = 0, Weight = 1f };
        }
    }
}
