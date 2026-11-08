using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public enum UHPAMantlePhase : byte { None, Reach, Rise, Transfer, Stand }

    /// <summary>
    /// A planned mantle (terrain spec §6b), built once by <see cref="MantleCycle.TryPlan"/> from an allowed
    /// query result. Blittable; the controller keeps it and passes it every frame in
    /// <see cref="UHPAMantleCommand"/>. World metres; the ledge frame is Into (horizontal, into the ledge) and
    /// Right (along the edge); depths are signed distances from the face plane along Into.
    /// </summary>
    public struct UHPAMantlePlan
    {
        public byte Valid;
        public UHPAMantleClass Class;
        /// <summary>1 when the left leg leads (it reaches the top first).</summary>
        public byte LeadLeft;
        public byte LeftPalmUsed, RightPalmUsed;
        /// <summary>T in seconds: k·√(L/g) + c·Δh/L (k, c: profile settings).</summary>
        public float Duration;
        public float Height;
        public float3 StartRoot;
        public quaternion StartRotation;
        /// <summary>Yaw facing the ledge; the root turns to it during the reach.</summary>
        public quaternion Rotation;
        public float3 Into, Right;
        /// <summary>Edge point on the centre line, at the top height.</summary>
        public float3 EdgePoint;
        public float3 TopNormal;
        public float StartDepth, StandoffDepth, StandDepth, Lateral;
        public float3 LeftPalm, RightPalm;
        /// <summary>Sole contacts on the top where the lead and trail feet end.</summary>
        public float3 LeadLanding, TrailLanding;
        /// <summary>PullPress only: the lead knee on the top and the kneeling ankle behind it.</summary>
        public float3 KneePoint, KneelAnkle;
        /// <summary>World height of the hips joint during the leg transfer and when standing on the top.</summary>
        public float HipTransferHeight, HipStandHeight;
    }

    /// <summary>Per-frame mantle command in <see cref="UHPAGaitInput"/>. Time is normalized (0..1) and owned
    /// by the controller. Active 0 after Time reached 1 finishes the mantle; earlier it aborts (both blend
    /// back to the gait).</summary>
    public struct UHPAMantleCommand
    {
        public byte Active;
        public float Time;
        public UHPAMantlePlan Plan;
    }

    /// <summary>Gait-owned mantle state (inside <see cref="UHPAGaitState"/>).</summary>
    public struct UHPAMantleState
    {
        public byte Active;
        public float Time;
        /// <summary>1 → 0 after a finish or abort.</summary>
        public float BlendOut;
        public UHPAMantlePlan Plan;
        public float3 StartLeftAnkle, StartRightAnkle, StartHip, StartPelvisOffset;
        public quaternion StartLeftRotation, StartRightRotation, StartPelvisRotation, StartHead;
        public float StartLean, StartCounterYaw;
    }

    /// <summary>Mantle part of <see cref="UHPAGaitOutput"/>. Palm points are world sole-of-hand targets on the
    /// top (lifted while reaching); the weights already include Blend.</summary>
    public struct UHPAMantleOutput
    {
        public float Blend;
        public UHPAMantlePhase Phase;
        public float Time;
        public float3 LeftPalm, RightPalm, PalmNormal;
        public float LeftPalmWeight, RightPalmWeight;
        /// <summary>1 while the palm rests fixed on the top (planted, not reaching or releasing).</summary>
        public byte LeftPalmPlanted, RightPalmPlanted;
    }

    /// <summary>
    /// Mantle (terrain spec §6b): the controller owns the root and moves it along <see cref="SampleRoot"/>
    /// with gravity off; the gait places hands and feet on the probed contacts.
    /// <para>Use: on the button press run <see cref="UHPAMantleProbes"/> (or <see cref="UHPAMantleQuery"/>);
    /// if allowed, <see cref="TryPlan"/>; then each frame advance t += dt / plan.Duration, put the root at
    /// SampleRoot(plan, t) and pass {Active = 1, Time = t, Plan} in UHPAGaitInput.Mantle. After t reaches 1
    /// pass Active = 0 and give gravity back (or pass Active = 0 earlier to abort).</para>
    /// <para>Phases (fractions of T, spec hypotheses): reach and plant palms 0–0.2; rise with the trunk over
    /// the hands 0.2–0.55; lead-leg transfer, root holding by the edge, 0.55–0.8; stand up, hands released
    /// once the pelvis is over the edge, 0.8–1. All other numbers below are hypotheses unless a source is
    /// named; sizes are fractions of the body height H and leg reach L.</para>
    /// </summary>
    public static class MantleCycle
    {
        public const float ReachEnd = .2f, RiseEnd = .55f, TransferEnd = .8f;
        /// <summary>Lead foot onto the top (StepUp/Press). PullPress: knee until KneeEnd, foot until PullLeadEnd.</summary>
        public const float LeadEnd = .72f, KneeEnd = .64f, PullLeadEnd = .77f;
        public const float TrailEnd = .96f;
        /// <summary>The hips rise to standing height from here to the end, while they move over the edge with
        /// the root. From 0.88 the stand-up took 0.12 T and peaked at 45 g at the hips (Watcher).</summary>
        public const float HipUpStart = .8f;
        /// <summary>Hip-to-lead-ankle distance during the transfer (knee comfortably bent), fraction of L.</summary>
        public const float TransferLegFraction = .8f;
        /// <summary>PullPress: hip joint height over the top while the knee goes up, fraction of L.</summary>
        public const float KneeHipFraction = .25f;
        /// <summary>Shoulder-wrist distance kept while a palm is planted, fraction of the arm's maximum.</summary>
        public const float ArmDistanceFraction = .88f;
        public const float MaximumPitchDegrees = 80f;
        /// <summary>Palms release over this much hip travel past the edge (fraction of L).</summary>
        public const float ReleaseFraction = .2f;
        public const float BlendOutSeconds = .25f;
        /// <summary>Hands hover this high over the top before setting down (fraction of L).</summary>
        public const float HandHoverFraction = .1f;

        public static UHPAMantlePhase PhaseAt(float t)
            => t < ReachEnd ? UHPAMantlePhase.Reach : t < RiseEnd ? UHPAMantlePhase.Rise
                : t < TransferEnd ? UHPAMantlePhase.Transfer : UHPAMantlePhase.Stand;

        /// <summary>T = k·√(L/g) + c·Δh/L, seconds.</summary>
        public static float Duration(in UHPABodyData body, in UHPAGaitSettings s, float height)
        {
            float l = math.max(body.MinimumLegReach, 1e-4f);
            return s.MantleTimeK * math.sqrt(l / math.max(s.Gravity, 1e-3f)) + s.MantleTimeC * height / l;
        }

        private static float S(float u) => GaitMath.SmootherStep(u);

        /// <summary>Plan a mantle from an allowed query result. False when the result is not allowed.</summary>
        public static bool TryPlan(in UHPAMantleResult result, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAMantleQueryInput input, out UHPAMantlePlan plan)
        {
            plan = default;
            if (result.Allowed == 0) return false;
            float l = body.MinimumLegReach, h = body.Height;
            float3 up = new float3(0, 1, 0);
            plan.Class = result.Class;
            plan.Height = result.Height;
            plan.Into = result.Into;
            plan.Right = result.Right;
            plan.EdgePoint = result.EdgePoint;
            plan.TopNormal = math.normalizesafe(result.TopNormal, up);
            plan.StartRoot = input.RootPosition;
            plan.StartRotation = input.RootRotation;
            plan.Rotation = quaternion.LookRotationSafe(result.Into, up);
            float3 relative = input.RootPosition - result.EdgePoint;
            relative.y = 0f;
            plan.StartDepth = math.dot(relative, result.Into);
            plan.Lateral = math.dot(relative, result.Right);
            float footLength = s.FootLengthHeightFraction * h;
            // The toes need room in front of the root as well as the capsule (hypothesis: 0.65 foot + 0.03 L).
            float standoff = math.max(math.max(input.CapsuleRadius, 0f), .65f * footLength + .03f * l);
            plan.StandoffDepth = math.max(plan.StartDepth, -standoff);
            plan.StandDepth = UHPAMantleQuery.StandDepth(body, s, input.CapsuleRadius);
            plan.Duration = Duration(body, s, result.Height);
            plan.LeadLeft = 1;
            plan.LeftPalm = result.LeftPalm;
            plan.RightPalm = result.RightPalm;
            if (result.Class == UHPAMantleClass.StepUp)
            {
                // One palm: the hand opposite the lead leg, unless it is holding something.
                bool right = input.RightHandHeld == 0;
                plan.RightPalmUsed = (byte)(right ? 1 : 0);
                plan.LeftPalmUsed = (byte)(right ? 0 : 1);
            }
            else plan.LeftPalmUsed = plan.RightPalmUsed = 1;

            float3 stand = result.EdgePoint + result.Into * plan.StandDepth + result.Right * plan.Lateral;
            var lead = plan.LeadLeft != 0 ? body.LeftLeg : body.RightLeg;
            var trail = plan.LeadLeft != 0 ? body.RightLeg : body.LeftLeg;
            float3 leadNeutral = Neutral(body, s, lead, plan.LeadLeft != 0, stand, plan);
            plan.TrailLanding = Neutral(body, s, trail, plan.LeadLeft == 0, stand, plan);
            // Rest pelvis on the top exactly as the gait computes it (lower foot, PelvisRestLowerFraction).
            float support = math.min(math.dot(leadNeutral - stand - math.mul(plan.Rotation, lead.ContactReference), up),
                math.dot(plan.TrailLanding - stand - math.mul(plan.Rotation, trail.ContactReference), up));
            plan.HipStandHeight = stand.y + body.HipsReference.y + support - s.PelvisRestLowerFraction * l;

            float3 transferRoot = result.EdgePoint + result.Into * plan.StandoffDepth + result.Right * plan.Lateral;
            float3 hipJoint = transferRoot + math.mul(plan.Rotation, lead.UpperReference);
            float jointBelowHips = lead.UpperReference.y - body.HipsReference.y;
            float3 ankleOffset = math.mul(plan.Rotation, lead.EndReference - lead.ContactReference);
            float topY = result.EdgePoint.y;
            // The arms decide too: the hips stay low enough that the planted palms are reached with the trunk
            // pitched TransferPitchDegrees over the hands; never below the top (hip joint 0.05 L above it).
            float armHips = ArmLimitedHips(plan, body, s, transferRoot);
            float minimumHips = topY + .05f * l - jointBelowHips;
            if (result.Class == UHPAMantleClass.PullPress)
            {
                plan.LeadLanding = leadNeutral;
                float knee = lead.MiddleContactDepth;
                float thigh = .97f * lead.UpperLength;
                float hj = math.max(math.min(KneeHipFraction * l, armHips + jointBelowHips - topY), .1f * l);
                float3 kneePoint = default;
                // Lower the hips until the knee lands at least 0.08 L inside the edge (hypothesis).
                for (int i = 0; i < 6; i++)
                {
                    float rise = math.max(hj - knee, 0f);
                    float along = math.sqrt(math.max(0f, thigh * thigh - rise * rise));
                    float3 joint = hipJoint;
                    joint.y = topY;
                    kneePoint = joint + result.Into * along;
                    if (math.dot(kneePoint - result.EdgePoint, result.Into) >= .08f * l || hj <= .1f * l) break;
                    hj -= .03f * l;
                }
                kneePoint.y = topY + knee;
                plan.KneePoint = kneePoint;
                float ankleHeight = lead.KneelingAnkleHeight > 0f ? lead.KneelingAnkleHeight : .1f * l;
                float back = math.sqrt(math.max(0f, lead.LowerLength * lead.LowerLength - (ankleHeight - knee) * (ankleHeight - knee)));
                float3 kneel = kneePoint - result.Into * back;
                kneel.y = topY + ankleHeight;
                plan.KneelAnkle = kneel;
                plan.HipTransferHeight = topY + hj - jointBelowHips;
            }
            else
            {
                // Lead foot at its standing spot if the transfer hip reaches it with the knee bent
                // (TransferLegFraction); otherwise closer to the edge, heel at least 0.03 L inside.
                float minimumDepth = .5f * footLength + .03f * l;
                float3 landing = leadNeutral;
                float reach = TransferLegFraction * l;
                float v = 0f;
                for (int i = 0; i < 8; i++)
                {
                    float3 ankle = landing + ankleOffset;
                    float3 d = ankle - hipJoint;
                    float dx = math.length(new float3(d.x, 0, d.z));
                    v = math.sqrt(math.max(reach * reach - dx * dx, .04f * l * l));
                    if (dx <= .95f * reach) break;
                    float depth = math.dot(landing - result.EdgePoint, result.Into);
                    if (depth <= minimumDepth) break;
                    landing -= result.Into * math.min(.05f * l, depth - minimumDepth);
                }
                plan.LeadLanding = landing;
                plan.HipTransferHeight = landing.y + ankleOffset.y + v - jointBelowHips;
            }
            plan.HipTransferHeight = math.max(math.min(plan.HipTransferHeight, armHips), minimumHips);
            plan.Valid = 1;
            return true;
        }

        /// <summary>Trunk pitch over the hands at the leg transfer (hypothesis).</summary>
        public const float TransferPitchDegrees = 45f;

        // Highest hips height (world) at which every used palm is within ArmDistanceFraction of the arm's
        // maximum from its shoulder, the trunk pitched TransferPitchDegrees, root at the transfer standoff.
        private static float ArmLimitedHips(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s, float3 root)
        {
            float best = float.MaxValue;
            quaternion pitch = quaternion.RotateX(math.radians(TransferPitchDegrees));
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? plan.LeftPalmUsed : plan.RightPalmUsed) == 0) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 wrist = (left ? plan.LeftPalm : plan.RightPalm) + plan.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float3 hips = root + math.mul(plan.Rotation, body.HipsReference);
                float3 shoulder = hips + math.mul(plan.Rotation, math.mul(pitch, arm.UpperReference - body.HipsReference));
                float3 d = shoulder - wrist;
                float horizontal = math.length(new float3(d.x, 0, d.z));
                float target = ArmDistanceFraction * CrawlBodySolver.MaximumArmDistance(arm);
                float vertical = math.sqrt(math.max(0f, target * target - horizontal * horizontal));
                best = math.min(best, wrist.y + vertical - (shoulder.y - hips.y));
            }
            return best;
        }

        private static float3 Neutral(in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData limb, bool left,
            float3 stand, in UHPAMantlePlan plan)
        {
            // Same neutral stance as the gait (GaitCycle.Neutral): contact reference, at least half a hip apart.
            float3 point = limb.ContactReference;
            float width = GaitMath.HipWidth(body) * s.MinimumHalfWidthFraction;
            point.x = left ? math.min(point.x, -width) : math.max(point.x, width);
            float3 world = stand + math.mul(plan.Rotation, point);
            return GaitMath.Project(world, plan.EdgePoint, plan.TopNormal);
        }

        /// <summary>Root path the controller follows (normalized time t). Rises vertically at the standoff
        /// (a capsule radius from the face), holds during the leg transfer, then moves to the stand point.</summary>
        public static void SampleRoot(in UHPAMantlePlan plan, float t, out float3 position, out quaternion rotation)
        {
            t = math.saturate(t);
            float depth = t < ReachEnd ? math.lerp(plan.StartDepth, plan.StandoffDepth, S(t / ReachEnd))
                : t < TransferEnd ? plan.StandoffDepth
                : math.lerp(plan.StandoffDepth, plan.StandDepth, S((t - TransferEnd) / (1f - TransferEnd)));
            float y = t < ReachEnd ? plan.StartRoot.y
                : math.lerp(plan.StartRoot.y, plan.EdgePoint.y, S((t - ReachEnd) / (RiseEnd - ReachEnd)));
            position = plan.EdgePoint + plan.Into * depth + plan.Right * plan.Lateral;
            position.y = y;
            rotation = math.slerp(plan.StartRotation, plan.Rotation, S(t / ReachEnd));
        }

        /// <summary>Trunk pitch style (degrees) before the palm reach constraint: hypotheses.</summary>
        public static float StylePitchDegrees(float t)
        {
            if (t < ReachEnd) return 15f * S(t / ReachEnd);
            if (t < RiseEnd) return math.lerp(15f, 30f, S((t - ReachEnd) / (RiseEnd - ReachEnd)));
            if (t < TransferEnd) return 30f;
            if (t < .92f) return math.lerp(30f, 10f, S((t - TransferEnd) / (.92f - TransferEnd)));
            return math.lerp(10f, 0f, S((t - .92f) / .08f));
        }
    }

    public static partial class GaitCycle
    {
        private struct MantleFrame
        {
            public float3 Hip;
            public quaternion Rotation, Pelvis;
            public float Pitch;
            public float LeftPalmWeight, RightPalmWeight;
            public float LeftReach, RightReach;
            public byte LeftPlanted, RightPlanted;
        }

        /// <summary>Start, finish or abort the mantle. True while the mantle is active: the gait cycle is
        /// frozen (no root-jump reset, no stepping) and the mantle pose replaces it.</summary>
        internal static bool MantleAdvance(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            var command = input.Mantle;
            if (command.Active != 0 && command.Plan.Valid != 0)
            {
                if (state.Mantle.Active == 0) MantleCapture(ref state, body, command.Plan);
                state.Mantle.Active = 1;
                state.Mantle.Plan = command.Plan;
                state.Mantle.Time = math.saturate(command.Time);
                state.Mantle.BlendOut = 0f;
                state.PreviousRootPosition = input.RootPosition;
                state.PreviousRootRotation = input.RootRotation;
                return true;
            }
            if (state.Mantle.Active != 0)
            {
                state.Mantle.Active = 0;
                state.Mantle.BlendOut = 1f;
                MantleReseed(ref state, body, s, input, state.Mantle.Time >= 1f - 1e-3f);
            }
            else if (state.Mantle.BlendOut > 0f)
                state.Mantle.BlendOut = math.max(0f, state.Mantle.BlendOut - input.DeltaTime / MantleCycle.BlendOutSeconds);
            return false;
        }

        internal static bool MantleEngaged(in UHPAGaitState state) => state.Mantle.Active != 0 || state.Mantle.BlendOut > 0f;

        private static void MantleCapture(ref UHPAGaitState state, in UHPABodyData body, in UHPAMantlePlan plan)
        {
            ref var m = ref state.Mantle;
            var last = state.LastOutput;
            var previous = state.PreviousInput;
            m.StartLeftAnkle = last.LeftFoot.Position;
            m.StartRightAnkle = last.RightFoot.Position;
            m.StartLeftRotation = last.LeftFoot.Rotation;
            m.StartRightRotation = last.RightFoot.Rotation;
            m.StartPelvisOffset = last.PelvisOffsetInRoot;
            m.StartPelvisRotation = last.PelvisRotation;
            m.StartHead = last.HeadRotation;
            m.StartLean = last.TorsoLeanRadians;
            m.StartCounterYaw = last.TorsoCounterYawRadians;
            m.StartHip = previous.RootPosition + math.mul(previous.RootRotation, body.HipsReference + last.PelvisOffsetInRoot);
        }

        // Gait state under the mantle's end pose: feet planted where the mantle put them (finish) or under the
        // root on the host's ground (abort), pelvis at rest, cycle at rest. Not a reset (ResetCount unchanged).
        private static void MantleReseed(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, bool finished)
        {
            ref var plan = ref state.Mantle.Plan;
            int leftSteps = state.LeftFoot.StepCount + 1, rightSteps = state.RightFoot.StepCount + 1;
            if (finished)
            {
                bool leadLeft = plan.LeadLeft != 0;
                SeedFoot(ref state.LeftFoot, body.LeftLeg, s, input, true, leadLeft ? plan.LeadLanding : plan.TrailLanding, plan.TopNormal);
                SeedFoot(ref state.RightFoot, body.RightLeg, s, input, false, leadLeft ? plan.TrailLanding : plan.LeadLanding, plan.TopNormal);
            }
            else
            {
                InitializeFoot(ref state.LeftFoot, body.LeftLeg, body, s, input, true);
                InitializeFoot(ref state.RightFoot, body.RightLeg, body, s, input, false);
            }
            state.LeftFoot.StepCount = leftSteps;
            state.RightFoot.StepCount = rightSteps;
            state.Transition = UHPAGaitTransition.Rest;
            state.TransitionSeconds = 0f;
            state.Phase = 0f;
            state.Mode = UHPAGaitMode.Idle;
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = float3.zero;
            state.Froude = 0f;
            state.PelvisVelocity = float3.zero;
            state.PelvisRotation = quaternion.identity;
            state.TorsoLeanRadians = state.TorsoCounterYawRadians = state.HeadPitchRadians = 0f;
            state.StairTread = 0f;
            state.StairEdgeValid = state.StairLastRiserValid = 0;
            state.PelvisOffsetInRoot = new float3(0, SupportHeight(body, state, input) - s.PelvisRestLowerFraction * body.MinimumLegReach, 0);
            state.PreviousRootPosition = input.RootPosition;
            state.PreviousRootRotation = input.RootRotation;
        }

        private static void SeedFoot(ref UHPAFootGaitState foot, in UHPALimbData limb, in UHPAGaitSettings s,
            in UHPAGaitInput input, bool left, float3 contact, float3 normal)
        {
            foot = default;
            foot.Pivots = left ? input.LeftPivots : input.RightPivots;
            foot.Planted = 1;
            foot.ContactPosition = foot.LiftoffPoint = foot.LandingTarget = foot.LastPlantPosition = contact;
            foot.ContactRotation = foot.LiftoffRotation = foot.LandingRotation = GaitMath.FootRotation(input.RootRotation, limb, normal, s);
            foot.Normal = foot.LiftoffNormal = foot.LandingNormal = normal;
            CaptureAnchors(ref foot, input);
        }

        internal static void MantleApply(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            output.Mantle = default;
            float blend = state.Mantle.Active != 0 ? 1f : GaitMath.SmootherStep(state.Mantle.BlendOut);
            if (blend <= 0f) return;
            ref var m = ref state.Mantle;
            ref var plan = ref m.Plan;
            float t = m.Time;
            var frame = MantleFrameAt(m, body, s, t);
            MantleFeet(m, body, s, t, frame, out var left, out var right);
            float3 offset = math.mul(math.inverse(input.RootRotation), frame.Hip - input.RootPosition) - body.HipsReference;
            float reach = GaitMath.SmootherStep(t / MantleCycle.ReachEnd);
            output.LeftFoot = MixFoot(output.LeftFoot, left, blend);
            output.RightFoot = MixFoot(output.RightFoot, right, blend);
            output.PelvisOffsetInRoot = math.lerp(output.PelvisOffsetInRoot, offset, blend);
            output.PelvisRotation = math.slerp(output.PelvisRotation, frame.Pelvis, blend);
            output.TorsoLeanRadians = math.lerp(output.TorsoLeanRadians, m.StartLean * (1f - reach), blend);
            output.TorsoCounterYawRadians = math.lerp(output.TorsoCounterYawRadians, m.StartCounterYaw * (1f - reach), blend);
            // The head keeps 60% of the trunk pitch off the gaze, looking at the top (hypothesis).
            quaternion head = math.slerp(m.StartHead, quaternion.RotateX(-.6f * frame.Pitch), reach);
            output.HeadRotation = math.slerp(output.HeadRotation, head, blend);
            // Arm clearance (root-frame torso silhouette) does not hold with the trunk pitched over the hands.
            output.LeftHand.HasArmClearance = output.RightHand.HasArmClearance = 0;
            output.Mantle = new UHPAMantleOutput
            {
                Blend = blend,
                Phase = MantleCycle.PhaseAt(t),
                Time = t,
                LeftPalm = PalmPath(plan, body, plan.LeftPalm, frame.LeftReach),
                RightPalm = PalmPath(plan, body, plan.RightPalm, frame.RightReach),
                PalmNormal = plan.TopNormal,
                LeftPalmWeight = frame.LeftPalmWeight * blend,
                RightPalmWeight = frame.RightPalmWeight * blend,
                LeftPalmPlanted = state.Mantle.Active != 0 ? frame.LeftPlanted : (byte)0,
                RightPalmPlanted = state.Mantle.Active != 0 ? frame.RightPlanted : (byte)0
            };
        }

        private static UHPAFootGaitOutput MixFoot(in UHPAFootGaitOutput gait, in UHPAFootGaitOutput mantle, float blend)
            => new UHPAFootGaitOutput
            {
                Position = math.lerp(gait.Position, mantle.Position, blend),
                Rotation = math.slerp(gait.Rotation, mantle.Rotation, blend),
                ContactPosition = math.lerp(gait.ContactPosition, mantle.ContactPosition, blend),
                Planted = blend >= .5f ? mantle.Planted : gait.Planted,
                Weight = 1f
            };

        // The hand comes up behind the face, over the top at hover height, then sets down (u = reach 0..1).
        private static float3 PalmPath(in UHPAMantlePlan plan, in UHPABodyData body, float3 palm, float u)
        {
            if (u >= 1f) return palm;
            float l = body.MinimumLegReach;
            float hover = MantleCycle.HandHoverFraction * l * (1f - GaitMath.SmootherStep((u - .4f) / .6f));
            float back = (UHPAMantleQuery.HalfPalm(body) + .05f * l) * (1f - GaitMath.SmootherStep((u - .5f) / .5f));
            return palm + plan.TopNormal * hover - plan.Into * back;
        }

        private static float3 Wrist(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData arm, float3 palm)
            => palm + plan.TopNormal * CrawlContact.PalmDepth(arm, body, s);

        // Hips path, trunk pitch and palm weights at normalized time t (world; root rotation from the plan).
        private static MantleFrame MantleFrameAt(in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s, float t)
        {
            ref readonly var plan = ref m.Plan;
            float l = body.MinimumLegReach;
            MantleCycle.SampleRoot(plan, t, out float3 root, out quaternion rotation);
            float w = GaitMath.SmootherStep(t / MantleCycle.ReachEnd);
            float3 hip = root + math.mul(rotation, body.HipsReference + m.StartPelvisOffset * (1f - w));
            float y0 = m.StartHip.y;
            float transfer = plan.HipTransferHeight;
            // A low ledge for short arms: the hips crouch to the transfer height while the hands reach.
            float crouch = math.min(y0, transfer);
            float y = t < MantleCycle.ReachEnd ? math.lerp(y0, crouch, w)
                : t < MantleCycle.RiseEnd ? math.lerp(crouch, transfer, GaitMath.SmootherStep((t - MantleCycle.ReachEnd) / (MantleCycle.RiseEnd - MantleCycle.ReachEnd)))
                : t < MantleCycle.HipUpStart ? transfer
                : math.lerp(transfer, plan.HipStandHeight, GaitMath.SmootherStep((t - MantleCycle.HipUpStart) / (1f - MantleCycle.HipUpStart)));
            hip.y = y;
            quaternion pelvisBase = math.slerp(m.StartPelvisRotation, quaternion.identity, w);
            float style = math.radians(MantleCycle.StylePitchDegrees(t));
            // Palms: reach in over the first phase, release once the hips pass over the edge.
            float reach = math.saturate(t / MantleCycle.ReachEnd);
            float hipDepth = math.dot(hip - plan.EdgePoint, plan.Into);
            float release = 1f - GaitMath.SmootherStep(hipDepth / (MantleCycle.ReleaseFraction * l));
            var frame = new MantleFrame { Hip = hip, Rotation = rotation, LeftReach = reach, RightReach = reach };
            float pitch = style;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? plan.LeftPalmUsed : plan.RightPalmUsed) == 0) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 wrist = Wrist(plan, body, s, arm, left ? plan.LeftPalm : plan.RightPalm);
                float maximum = CrawlBodySolver.MaximumArmDistance(arm);
                float target = MantleCycle.ArmDistanceFraction * maximum;
                float required = RequiredPitch(body, arm, hip, rotation, pelvisBase, wrist, style, target, out float distance);
                // Out of reach even fully pitched: the palm lets go (smoothly) instead of overstretching the arm.
                float feasible = 1f - GaitMath.SmootherStep((distance - target) / (.07f * maximum));
                float weight = GaitMath.SmootherStep(reach / .6f) * release * feasible;
                pitch = math.max(pitch, math.lerp(style, required, weight));
                if (left) { frame.LeftPalmWeight = weight; frame.LeftPlanted = (byte)(reach >= 1f && release >= .999f && feasible >= .999f ? 1 : 0); }
                else { frame.RightPalmWeight = weight; frame.RightPlanted = (byte)(reach >= 1f && release >= .999f && feasible >= .999f ? 1 : 0); }
            }
            frame.Pitch = pitch;
            frame.Pelvis = math.mul(quaternion.RotateX(pitch), pelvisBase);
            return frame;
        }

        private static float3 Shoulder(in UHPABodyData body, in UHPALimbData arm, float3 hip, quaternion rotation,
            quaternion pelvisBase, float pitch)
            => hip + math.mul(rotation, math.mul(math.mul(quaternion.RotateX(pitch), pelvisBase), arm.UpperReference - body.HipsReference));

        // Smallest trunk pitch at or above the style pitch that brings the shoulder within target of the wrist
        // (pitching forward lowers the shoulder towards a palm ahead of and below it). Bisection.
        private static float RequiredPitch(in UHPABodyData body, in UHPALimbData arm, float3 hip, quaternion rotation,
            quaternion pelvisBase, float3 wrist, float style, float target, out float distance)
        {
            float lo = style, hi = math.max(style, math.radians(MantleCycle.MaximumPitchDegrees));
            distance = math.distance(Shoulder(body, arm, hip, rotation, pelvisBase, lo), wrist);
            if (distance <= target) return lo;
            float far = math.distance(Shoulder(body, arm, hip, rotation, pelvisBase, hi), wrist);
            if (far > target) { distance = far; return hi; }
            for (int i = 0; i < 14; i++)
            {
                float mid = .5f * (lo + hi);
                if (math.distance(Shoulder(body, arm, hip, rotation, pelvisBase, mid), wrist) > target) lo = mid; else hi = mid;
            }
            distance = target;
            return hi;
        }

        private static float3 AnkleOffset(in UHPALimbData limb, quaternion rotation)
            => math.mul(math.mul(rotation, math.inverse(limb.EndRotationInRoot)), limb.EndReference - limb.ContactReference);

        // A foot below the top before its swing: it stays where it was while the leg reaches it, then hangs on
        // the leg's reach limit, toes kept 0.02 L off the face.
        private static float3 HangingAnkle(in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s, bool left,
            in MantleFrame frame, out byte planted)
        {
            ref readonly var plan = ref m.Plan;
            var leg = left ? body.LeftLeg : body.RightLeg;
            float3 ankle = left ? m.StartLeftAnkle : m.StartRightAnkle;
            quaternion rotation = left ? m.StartLeftRotation : m.StartRightRotation;
            float3 joint = frame.Hip + math.mul(frame.Rotation, math.mul(frame.Pelvis, leg.UpperReference - body.HipsReference));
            float limit = math.min(body.MinimumLegReach, leg.Reach) * s.LegExtensionLimit;
            float3 d = ankle - joint;
            float length = math.length(d);
            planted = (byte)(length <= limit ? 1 : 0);
            if (length > limit) ankle = joint + d * (limit / length);
            float3 sole = math.mul(math.mul(rotation, math.inverse(leg.EndRotationInRoot)),
                FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, 1));
            float toe = math.dot(ankle + sole - plan.EdgePoint, plan.Into);
            float allowed = -.02f * body.MinimumLegReach;
            if (toe > allowed && ankle.y < plan.EdgePoint.y) ankle -= plan.Into * (toe - allowed);
            return ankle;
        }

        // Swing in ankle space: up to the top plus clearance first, then over, then down onto the target.
        private static float3 SwingAnkle(float3 from, float3 to, float u, float peak)
        {
            float rise = GaitMath.SmootherStep(u / .45f), along = GaitMath.SmootherStep((u - .4f) / .45f);
            float down = GaitMath.SmootherStep((u - .8f) / .2f);
            float top = math.max(peak, math.max(from.y, to.y));
            float3 p = math.lerp(from, to, along);
            p.y = math.lerp(math.lerp(from.y, top, rise), to.y, down);
            return p;
        }

        private static void MantleFeet(in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s, float t,
            in MantleFrame frame, out UHPAFootGaitOutput left, out UHPAFootGaitOutput right)
        {
            ref readonly var plan = ref m.Plan;
            bool leadLeft = plan.LeadLeft != 0;
            bool pull = plan.Class == UHPAMantleClass.PullPress;
            float leadEnd = pull ? MantleCycle.PullLeadEnd : MantleCycle.LeadEnd;
            float trailStart = leadEnd + .02f;
            left = MantleFoot(m, body, s, t, frame, true, leadLeft, pull, leadEnd, trailStart);
            right = MantleFoot(m, body, s, t, frame, false, !leadLeft, pull, leadEnd, trailStart);
        }

        private static UHPAFootGaitOutput MantleFoot(in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s,
            float t, in MantleFrame frame, bool left, bool lead, bool pull, float leadEnd, float trailStart)
        {
            ref readonly var plan = ref m.Plan;
            var leg = left ? body.LeftLeg : body.RightLeg;
            float l = body.MinimumLegReach;
            quaternion start = left ? m.StartLeftRotation : m.StartRightRotation;
            quaternion onTop = GaitMath.FootRotation(plan.Rotation, leg, plan.TopNormal, s);
            float3 landing = lead ? plan.LeadLanding : plan.TrailLanding;
            float3 landingAnkle = landing + AnkleOffset(leg, onTop);
            float peak = plan.EdgePoint.y + (leg.EndReference - leg.ContactReference).y + s.FootLiftFraction * l;
            float swingStart = lead ? MantleCycle.RiseEnd : trailStart;
            float swingEnd = lead ? leadEnd : MantleCycle.TrailEnd;
            float3 ankle;
            quaternion rotation;
            byte planted;
            if (t < swingStart)
            {
                ankle = HangingAnkle(m, body, s, left, frame, out planted);
                rotation = start;
            }
            else if (t >= swingEnd)
            {
                ankle = landingAnkle;
                rotation = onTop;
                planted = 1;
            }
            else
            {
                var from = MantleFrameAt(m, body, s, swingStart);
                float3 fromAnkle = HangingAnkle(m, body, s, left, from, out _);
                planted = 0;
                if (lead && pull)
                {
                    CrawlContact.KneelingFoot(leg, out quaternion kneelLocal, out _);
                    quaternion kneel = math.mul(plan.Rotation, kneelLocal);
                    if (t < MantleCycle.KneeEnd)
                    {
                        // Knee first: the shin comes up behind the knee point, the knee lands on the top.
                        float u = (t - swingStart) / (MantleCycle.KneeEnd - swingStart);
                        ankle = math.lerp(fromAnkle, plan.KneelAnkle, GaitMath.SmootherStep(u));
                        ankle.y += math.sin(math.PI * math.saturate(u)) * s.FootLiftFraction * l;
                        rotation = math.slerp(start, kneel, GaitMath.SmootherStep(u));
                    }
                    else
                    {
                        float u = (t - MantleCycle.KneeEnd) / (swingEnd - MantleCycle.KneeEnd);
                        ankle = SwingAnkle(plan.KneelAnkle, landingAnkle, u, peak);
                        rotation = math.slerp(kneel, onTop, GaitMath.SmootherStep(u / .6f));
                    }
                }
                else
                {
                    float u = (t - swingStart) / (swingEnd - swingStart);
                    ankle = SwingAnkle(fromAnkle, landingAnkle, u, peak);
                    rotation = math.slerp(start, onTop, GaitMath.SmootherStep((u - .4f) / .45f));
                }
            }
            return new UHPAFootGaitOutput
            {
                Position = ankle,
                Rotation = rotation,
                ContactPosition = ankle - AnkleOffset(leg, rotation),
                Planted = planted,
                Weight = 1f
            };
        }
    }
}
