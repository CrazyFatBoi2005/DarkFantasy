using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Healthy four/three support crawl; contact anchors live in world metres.</summary>
    public static class CrawlCycle
    {
        // Diagonal couplets (hand with the opposite knee, hand slightly first) as measured in human
        // hands-and-knees crawling (Righetti et al. 2015; Freedland & Bertenthal 1994; Patrick et al.
        // 2009). Knee duty factor 50-70%, hands about 8 points higher; stride ~0.8 L so that swing
        // lasts ~0.3-0.55 s at crawl speed (speed changes stance, not swing).
        public const float KneeDuty = .6f;
        public const float PalmDuty = .68f;
        public const float FourSupportDuty = KneeDuty;
        // One hand busy: the free palm and both knees swing one at a time (needs duty >= 2/3).
        public const float ThreeSupportDuty = .7f;

        public static float Duty(bool threeSupports, bool palm = false)
            => threeSupports ? ThreeSupportDuty : palm ? PalmDuty : KneeDuty;
        public const float DiagonalLag = .1f;
        /// <summary>Shortest crawl swing (Righetti et al. 2015: swing 0.3-0.55 s).</summary>
        public const float MinimumSwingSeconds = .3f;
        /// <summary>Longest crawl swing (same source): a slowing body does not stretch the swing.</summary>
        public const float MaximumSwingSeconds = .55f;
        public const float PalmWidening = .1f;

        public static float Duty(bool threeSupports) => threeSupports ? ThreeSupportDuty : FourSupportDuty;

        public static float SpeedCap(in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
            => input.LeftHandHeld != 0 && input.RightHandHeld != 0 ? 0f
                : math.sqrt(settings.CrawlFroude * settings.Gravity * math.max(body.MinimumLegReach, 1e-4f))
                    * (input.LeftHandHeld != 0 || input.RightHandHeld != 0 ? settings.CrawlHeldSpeedFactor : 1f)
                    * (input.LeftLegMissing != 0 ? settings.CrawlMissingLegSpeedFactor : 1f)
                    * (input.RightLegMissing != 0 ? settings.CrawlMissingLegSpeedFactor : 1f);

        /// <summary>A lost leg has no knee support (see <see cref="UHPAGaitInput.LeftLegMissing"/>).</summary>
        public static bool LegMissing(in UHPAGaitInput input, bool left) => (left ? input.LeftLegMissing : input.RightLegMissing) != 0;
        /// <summary>Three (or fewer) supports: a held hand or a missing leg takes its slot out of the cycle.</summary>
        public static bool ReducedSupports(in UHPAGaitInput input)
            => input.LeftHandHeld != 0 || input.RightHandHeld != 0 || input.LeftLegMissing != 0 || input.RightLegMissing != 0;

        // Indices are LH, RK, RH, LK. A missing hand consumes no swing slot. Phase >= duty is swing.
        // backward: crawl weight travelling opposite the facing (UHPACrawlState.Backward). The limb that leads
        // into new ground leads its couplet, so backward the knee swings slightly before its diagonal hand
        // (mirror of the forward pattern; hypothesis, no backward-crawl data found).
        public static float PhaseForSupport(float phase, int supportIndex, bool threeSupports = false, float backward = 0f)
        {
            // Four supports: LH 0, RK lag, RH .5, LK .5 + lag (swing starts at the offset).
            float offset = threeSupports ? (supportIndex == 3 ? 2f / 3f : supportIndex / 3f)
                : (supportIndex >> 1) * .5f + (supportIndex & 1) * DiagonalLag * (1f - 2f * math.saturate(backward));
            return math.frac(phase - offset + Duty(threeSupports, (supportIndex & 1) == 0));
        }

        internal static void Integrate(ref UHPACrawlState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            bool allowed = input.CrawlRequested != 0 && !(input.LeftHandHeld != 0 && input.RightHandHeld != 0);
            float target = allowed ? 1f : 0f;
            if (allowed && input.CrawlImmediate != 0 && state.Blend < 1f) state.Blend = 1f;
            state.Blend = math.clamp(state.Blend + (allowed ? 1f : -1f)
                * input.DeltaTime / settings.CrawlTransitionSeconds, 0f, 1f);
            if (state.Blend == 0f && target == 0f) { state.Initialized = 0; state.BodySolved = 0; return; }
            float nominalStride = settings.CrawlStrideFraction * math.max(body.MinimumLegReach, 1e-4f);
            if (state.Stride <= 0f || state.Initialized == 0) state.Stride = nominalStride;
            state.NominalPitch = CrawlBodySolver.NominalPitch(body, settings, nominalStride);
            state.DutyFactor = Duty(ReducedSupports(input));  // knee duty
            if (state.Initialized == 0)
            {
                state.Initialized = 1;
                state.Phase = 0f;
                state.StairRise = state.StairSeconds = 0f;
                state.Backward = 0f;
                state.DescendBackward = 0;
                state.TravelDirection = Horizontal(math.rotate(input.RootRotation, new float3(0, 0, 1)), input.RootRotation);
                Seed(ref state.LeftPalm, Landing(body,state,settings,input,true,true,0f), input.LeftPalmGroundHit, input);
                Seed(ref state.RightPalm, Landing(body,state,settings,input,false,true,0f), input.RightPalmGroundHit, input);
                Seed(ref state.LeftKnee, Landing(body,state,settings,input,true,false,0f), KneeHit(input,true), input);
                Seed(ref state.RightKnee, Landing(body,state,settings,input,false,false,0f), KneeHit(input,false), input);
                state.PreviousRootPosition = input.RootPosition;
                state.PreviousRootRotation = input.RootRotation;
            }
            float3 carried = Carry(state.PreviousRootPosition, input);
            quaternion carriedRotation = input.HasSupportTransport != 0
                ? math.mul(input.SupportDeltaRotation, state.PreviousRootRotation) : state.PreviousRootRotation;
            float distance = math.length(GaitMath.Planar(input.RootPosition - carried, input.GroundNormal));
            float yaw = math.abs(GaitMath.SignedYaw(carriedRotation, input.RootRotation, input.GroundNormal));
            float advance = (distance + yaw * TurningRadius(body)) / state.Stride;
            // Teleports reseed contacts instead of dragging planted supports across the room.
            if (distance > body.MinimumLegReach * settings.RootJumpFraction)
            {
                state.Initialized = 0;
                state.BodySolved = 0;
                state.PreviousRootPosition = input.RootPosition;
                return;
            }
            state.Phase = math.frac(state.Phase + advance);
            AdaptStride(ref state, body, settings, input, advance);
            UpdateTravel(ref state, body, settings, input, advance);
            float back = state.Backward;
            bool three = ReducedSupports(input);
            bool leftKneeLost = LegMissing(input, true), rightKneeLost = LegMissing(input, false);
            float lift = .035f * body.MinimumLegReach;
            float rise = 0f;
            // A lost leg keeps a phantom knee parked under the hip: it is re-seeded every frame so it is always
            // planted and in place when the leg is restored, and it carries no weight anywhere.
            if (rightKneeLost) Seed(ref state.RightKnee, Landing(body,state,settings,input,false,false,0f), KneeHit(input,false), input);
            else Update(ref state.RightKnee, Nominal(body,input,false,false),KneeHit(input,false),
                PhaseForSupport(state.Phase,1,three,back),advance,lift,input,body,state,settings,false,false,ref rise);
            if (leftKneeLost) Seed(ref state.LeftKnee, Landing(body,state,settings,input,true,false,0f), KneeHit(input,true), input);
            else Update(ref state.LeftKnee, Nominal(body,input,true,false),KneeHit(input,true),
                PhaseForSupport(state.Phase,3,three,back),advance,lift,input,body,state,settings,true,false,ref rise);
            // Palm slots: with one hand held the free palm takes slot 0; with a lost leg the supports are
            // LH, RK, RH (left leg lost) or LH, RH, LK (right leg lost), so the right palm moves to slot 1.
            int leftPalmSlot = input.LeftHandHeld != 0 ? 2 : 0;
            int rightPalmSlot = input.LeftHandHeld != 0 ? 0 : rightKneeLost && !leftKneeLost ? 1 : 2;
            Update(ref state.LeftPalm, Nominal(body,input,true,true), input.LeftPalmGroundHit,
                PhaseForSupport(state.Phase, leftPalmSlot,three,back), advance, lift, input, body, state, settings, true, true, ref rise);
            Update(ref state.RightPalm, Nominal(body,input,false,true), input.RightPalmGroundHit,
                PhaseForSupport(state.Phase, rightPalmSlot,three,back),advance,lift,input,body,state,settings,false,true,ref rise);
            state.StairSeconds += input.DeltaTime;
            if (rise > 0f)
            {
                state.StairRise = state.StairRise > 0f ? math.min(state.StairRise, rise) : rise;
                state.StairSeconds = 0f;
            }
            // Forgotten after one nominal cycle without a tread-to-tread landing.
            if (state.StairSeconds > nominalStride / math.max(SpeedCap(body, settings, input), 1e-4f) + MaximumSwingSeconds)
                state.StairRise = 0f;
            if (input.LeftHandHeld != 0) state.LeftPalm.Planted = 0;
            if (input.RightHandHeld != 0) state.RightPalm.Planted = 0;
            state.PreviousRootPosition = input.RootPosition;
            state.PreviousRootRotation = input.RootRotation;
        }

        internal static void Apply(ref UHPACrawlState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            output.CrawlRejected = input.CrawlRequested != 0 && input.LeftHandHeld != 0 && input.RightHandHeld != 0
                ? UHPACrawlRejectedReason.HandsOccupied : UHPACrawlRejectedReason.None;
            output.CrawlSpeedCap = SpeedCap(body,settings,input) * StairSpeedFactor(state, body, settings) * FacingSpeedFactor(state, input);
            output.CrawlDescendBackward = state.Blend > 0f ? state.DescendBackward : (byte)0;
            output.CrawlFacing = output.CrawlDescendBackward != 0 ? -state.TravelDirection : float3.zero;
            float blend = GaitMath.SmootherStep(state.Blend);
            output.CrawlBlend = blend;
            if (blend <= 0f) return;
            output.LeftKnee = Contact(state.LeftKnee);
            output.RightKnee = Contact(state.RightKnee);
            // Knee Rotation: world rotation from the flat-floor kneeling shin onto the terrain (ShinFrame).
            output.LeftKnee.Rotation = CrawlContact.ShinFrame(body.LeftLeg, input.RootRotation,
                SupportBase(state.LeftKnee), state.LeftKnee.Normal, input.LeftShinProfile);
            output.RightKnee.Rotation = CrawlContact.ShinFrame(body.RightLeg, input.RootRotation,
                SupportBase(state.RightKnee), state.RightKnee.Normal, input.RightShinProfile);
            // IK knee targets carry the scheduled roll (the anchor stays in ContactPosition).
            output.LeftKnee.Position += math.rotate(input.RootRotation, KneeRollOffset(state, state.LeftKnee, body.LeftLeg, input));
            output.RightKnee.Position += math.rotate(input.RootRotation, KneeRollOffset(state, state.RightKnee, body.RightLeg, input));
            output.LeftPalm = Contact(state.LeftPalm);
            output.RightPalm = Contact(state.RightPalm);
            if (LegMissing(input, true)) output.LeftKnee.Weight = 0f;
            if (LegMissing(input, false)) output.RightKnee.Weight = 0f;
            output.LeftPalm.Weight = input.LeftHandHeld != 0 ? 0f : 1f;
            output.RightPalm.Weight = input.RightHandHeld != 0 ? 0f : 1f;
            // Whole-body solve: pelvis position and orientation against all four supports.
            CrawlBodySolver.Solve(ref state, body, settings, input, out float3 offset, out quaternion pelvis);
            output.PelvisOffsetInRoot = math.lerp(output.PelvisOffsetInRoot,offset,blend);
            output.PelvisRotation = math.slerp(output.PelvisRotation,pelvis,blend);
            output.TorsoLeanRadians = math.lerp(output.TorsoLeanRadians,math.radians(18f),blend);
            output.TorsoCounterYawRadians *= 1f-blend;
            output.HeadRotation = math.slerp(output.HeadRotation,quaternion.RotateX(math.radians(-80f)),blend);
            // A held item keeps its arm under IK: the pose source tucks it into a carry pose.
            // Upright gait leaves a held arm unowned, so ownership fades in with the crawl.
            if (input.LeftHandHeld != 0) output.LeftHand.Weight = blend;
            if (input.RightHandHeld != 0) output.RightHand.Weight = blend;
            output.LeftFoot.ContactPosition = math.lerp(output.LeftFoot.ContactPosition, output.LeftKnee.ContactPosition,blend);
            output.RightFoot.ContactPosition = math.lerp(output.RightFoot.ContactPosition, output.RightKnee.ContactPosition,blend);
            if (blend >= .999f)
            {
                output.LeftFoot.Planted = output.LeftKnee.Planted;
                output.RightFoot.Planted = output.RightKnee.Planted;
            }
            output.Mode = UHPAGaitMode.Crawl;
        }


        private static float SwingActivity(in UHPAFootGaitState knee)
        {
            if (knee.Planted != 0) return 0f;
            float s = math.sin(math.PI*math.saturate(knee.SwingProgress));
            return s*s;
        }

        // Ground-level support point: the planted anchor, or the swing path without its lift arc.
        public static float3 SupportBase(in UHPAFootGaitState support) => support.Planted != 0
            ? support.LastPlantPosition
            : math.lerp(support.LiftoffPoint, support.LandingTarget, GaitMath.SmootherStep(support.SwingProgress));

        /// <summary>Stance load share: sin^2(pi x stance progress) while planted (peak mid-stance), 0 in swing.</summary>
        public static float StanceLoad(in UHPAFootGaitState support, float duty)
        {
            if (support.Planted == 0 || support.LiftPending != 0) return 0f;
            float s = support.Phase >= duty ? 0f : support.Phase / math.max(duty, 1e-4f);
            float load = math.sin(math.PI * s);
            return load * load;
        }

        /// <summary>Load weight of a support for the body solve: 1 planted, fading to 0 at mid-swing.</summary>
        public static float SupportWeight(in UHPAFootGaitState support) => 1f - SwingActivity(support);

        public static float TurningRadius(in UHPABodyData body)
            => math.max(GaitMath.HipWidth(body)*.5f, math.max(math.length(body.CrawlLeftShoulderOffset.xz),
                math.length(body.CrawlRightShoulderOffset.xz)));

        public static float3 PredictUpper(in UHPABodyData body, in UHPACrawlState state,
            in UHPAGaitInput input, bool left, bool palm, float seconds)
        {
            // Every support plans from the root-anchored nominal pelvis. The solved pelvis follows the
            // supports, so planning from it feeds back: with palms it did, the pelvis surged ~10 cm ahead
            // as a palm's load weight rose late in its swing, dragged the landing target with it, and
            // snapped back at touchdown.
            var leg = left ? body.LeftLeg : body.RightLeg;
            float groundY = math.dot(input.GroundPoint - input.RootPosition, input.GroundNormal);
            float3 offset = new float3(0, CrawlBodySolver.DesiredOffsetY(body, groundY, state.NominalPitch), 0);
            quaternion pelvis = math.mul(CrawlBodySolver.Incline(state, input), CrawlBodySolver.Nominal(state.NominalPitch));
            float3 upper = palm ? math.rotate(pelvis, CrawlBodySolver.ShoulderLocal(body, left))
                : math.rotate(pelvis, CrawlBodySolver.HipLocal(leg, body));
            quaternion rotation = math.mul(input.RootRotation,quaternion.RotateY(
                (input.YawRate-input.SupportYawRate)*seconds));
            float3 velocity = GaitMath.Planar(input.ActualVelocity-input.SupportVelocity,input.GroundNormal);
            return input.RootPosition+velocity*seconds+math.rotate(rotation,body.HipsReference+offset+upper);
        }

        // The line segment of predicted upper joints lies in a convex reach ball. Yaw is sampled
        // as well; the reserved 3% reach margin covers the arcs between these short samples.
        public static float3 Landing(in UHPABodyData body, in UHPACrawlState state,
            in UHPAGaitSettings settings, in UHPAGaitInput input, bool left, bool palm, float swingPhase,
            in UHPAGroundHit surface = default)
        {
            var limb = palm ? (left ? body.LeftArm : body.RightArm) : (left ? body.LeftLeg : body.RightLeg);
            float speed = math.length(GaitMath.Planar(input.ActualVelocity-input.SupportVelocity,input.GroundNormal));
            float rate = (speed+math.abs(input.YawRate-input.SupportYawRate)*TurningRadius(body))
                / math.max(state.Stride,MinimumStrideFraction*settings.CrawlStrideFraction*body.MinimumLegReach);
            // Predicted travel is velocity * phase / rate <= stride * phase, so a continuous floor on the
            // rate makes it fade to zero as the actor stops; a hard cut-off (old: 0 below 1e-5) flipped
            // the landing target between "far" and "here" while the speed hovered around it.
            float safeRate = math.max(rate, 1e-5f);
            // The swing ends within MaximumSwingSeconds even when the body nearly stops (see Update), so
            // the forecast horizon is bounded too; unbounded, a tiny yaw rate made the whole remaining
            // swing a turn and the landing target jumped whenever the controller's yaw rate changed.
            bool three = state.DutyFactor >= ThreeSupportDuty - 1e-4f;
            float duty = state.DutyFactor > 0f ? (three ? ThreeSupportDuty : Duty(false, palm)) : Duty(false, palm);
            float swing = math.min(swingPhase/safeRate, MaximumSwingSeconds*swingPhase/math.max(1f-duty, 1e-3f));
            // Stance length is phase-locked and unbounded while the body is nearly still; extrapolating the
            // instantaneous yaw rate over it gives about +-duty*stride/R radians for ANY non-zero yaw rate
            // (the turn itself advances the phase) and none at zero, so the target jumped whenever the
            // controller's yaw rate flickered. Forecast at most one stance at the profile's crawl speed.
            float stance = math.min(duty/safeRate, NominalStanceSeconds(body, settings, input, duty, state.Stride));
            float depth = palm ? CrawlContact.PalmDepth(limb, body, settings) : limb.MiddleContactDepth;
            // Palm landing stays within the stance arm for the whole predicted stance (radius below).
            // Knees return before the reach discs (see below).
            // Palms are planned within the comfortable stance arm (151 deg elbow); the extension limit
            // is kept for re-planning under disturbances, so planned stances do not sit on the trigger.
            float radius = palm ? CrawlBodySolver.PreferredArmDistance(limb) : limb.UpperLength;
            float3 normal = input.GroundNormal;
            float3 start = PredictUpper(body,state,input,left,palm,swing)-normal*depth;
            float3 end = PredictUpper(body,state,input,left,palm,swing+stance)-normal*depth;
            // Palms land mid-way through their stance reach. Knees touch down ahead of the hip by half
            // the stance travel and lift off as far behind: the planted knee stays put while the thigh
            // sweeps over it. Diagonal knees are half a cycle apart, so their thigh angles mirror and
            // ask for the same pelvis height (a small bob at twice the stride frequency).
            // Along the travel: backward the knee lands behind the hip and the hip passes back over it.
            float3 forwardDir = math.rotate(input.RootRotation,new float3(0,0,1)) * (1f - 2f * state.Backward);
            // Palms sit a little wider than the shoulders so the upper arm clears the chest and
            // clothing instead of dropping straight through them.
            float3 outward = math.rotate(input.RootRotation,new float3(left ? -1f : 1f,0,0))*(PalmWidening*limb.Reach);
            float3 point = palm ? Project((start+end)*.5f+outward,surface,input)
                : Project(start+forwardDir*(.5f*duty*state.Stride),default,input);
            // Knees: the inclined-thigh touchdown point is reachable by construction (the rolling shin
            // and the pelvis interval absorb stance travel); a reach disc with the palm margin would
            // drag it back under a near-vertical thigh.
            if (!palm) return point;
            // Stack-backed prediction cache: no arrays, IK calls, or repeated pelvis forecasts
            // inside the small plane-disc intersection solve.
            var centres = new FixedList128Bytes<float3>();
            var radii = new FixedList64Bytes<float>();
            // Palms must stay reachable for the whole stance (rigid arm, no roll). Knees only need
            // reach at touchdown: the rolling shin and the pelvis height interval absorb the rest,
            // and whole-stance discs that do not overlap would drag the knee ahead of the hip.
            int samples = palm ? 8 : 0;
            // Reach is measured to the surface the palm will rest on: the probe at its landing target when the
            // host supplies one (a tread below the plane through the nosings is farther from the shoulder than
            // that plane), else the controller's ground plane.
            float3 planePoint = surface.Valid != 0 ? surface.Point : input.GroundPoint;
            for (int sample=0;sample<=samples;sample++)
            {
                float3 upper = PredictUpper(body,state,input,left,palm,swing+(samples > 0 ? stance*sample/samples : 0f))-normal*depth;
                float altitude = math.dot(upper-planePoint,normal);
                centres.Add(upper-normal*altitude);
                radii.Add(math.sqrt(math.max(0,radius*radius-altitude*altitude)));
            }
            // Simultaneous (Cimmino) projection: each pass moves to the mean of the projections onto all
            // discs. It converges into the intersection when one exists and otherwise to the least-squares
            // compromise, varying continuously with the forecast. Cyclic projection (the previous loop)
            // oscillates between two points when the discs do not overlap, e.g. turning almost in place.
            for (int pass=0;pass<32;pass++)
            {
                float3 sum = float3.zero;
                int outside = 0;
                for (int sample=0;sample<centres.Length;sample++)
                {
                    float3 delta = point-centres[sample];
                    float distance = math.length(delta);
                    if (distance>radii[sample]) { sum += centres[sample]+delta*(radii[sample]/math.max(distance,1e-6f)); outside++; }
                    else sum += point;
                }
                if (outside == 0) break;
                point = sum/centres.Length;
            }
            return point;
        }

        /// <summary>Stance duration at the profile's crawl speed (the forecast horizon cap).</summary>
        public static float NominalStanceSeconds(in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input, float duty,
            float stride = 0f)
        {
            if (stride <= 0f) stride = settings.CrawlStrideFraction * math.max(body.MinimumLegReach, 1e-4f);
            float speed = math.max(SpeedCap(body, settings, input), 1e-4f);
            return duty * stride / speed;
        }

        /// <summary>Ground under a knee: its own probe, else the foot probe the walking host supplies.</summary>
        public static UHPAGroundHit KneeHit(in UHPAGaitInput input, bool left)
        {
            var knee = left ? input.LeftKneeGroundHit : input.RightKneeGroundHit;
            return knee.Valid != 0 ? knee : left ? input.LeftGroundHit : input.RightGroundHit;
        }

        private static float3 Nominal(in UHPABodyData body,in UHPAGaitInput input,bool left,bool palm)
        {
            var limb = palm ? (left ? body.LeftArm : body.RightArm) : (left ? body.LeftLeg : body.RightLeg);
            float3 local;
            if (palm)
            {
                // Horizontal torso puts shoulders ahead of the hips. Reuse measured shoulder spacing.
                local = new float3(limb.UpperReference.x+(left ? -1f : 1f)*PalmWidening*limb.Reach,0,
                    body.HipsReference.z + limb.UpperReference.y-body.HipsReference.y + .04f*body.MinimumLegReach);
            }
            else local = new float3(limb.UpperReference.x,0,body.HipsReference.z + .08f*body.MinimumLegReach);
            float3 point = input.RootPosition + math.rotate(input.RootRotation,local);
            return Project(point,default,input);
        }

        private static float3 Project(float3 point,in UHPAGroundHit hit,in UHPAGaitInput input)
        {
            float3 normal = hit.Valid != 0 ? math.normalizesafe(hit.Normal,input.GroundNormal) : input.GroundNormal;
            float3 ground = hit.Valid != 0 ? hit.Point : input.GroundPoint;
            return point-normal*math.dot(point-ground,normal);
        }

        private static void Seed(ref UHPAFootGaitState support,float3 point,in UHPAGroundHit hit,in UHPAGaitInput input)
        {
            support = default;
            support.ContactPosition = support.LastPlantPosition = Project(point,hit,input);
            support.Normal = hit.Valid != 0 ? math.normalizesafe(hit.Normal,input.GroundNormal) : input.GroundNormal;
            support.ContactRotation = quaternion.identity;
            support.Planted = 1;
        }

        private static float3 Carry(float3 point,in UHPAGaitInput input) => input.HasSupportTransport != 0
            ? input.SupportDeltaPosition + math.rotate(input.SupportDeltaRotation,point) : point;

        private static void Update(ref UHPAFootGaitState support,float3 nominal,in UHPAGroundHit hit,
            float phase,float advance,float lift,in UHPAGaitInput input, in UHPABodyData body,
            in UHPACrawlState crawl, in UHPAGaitSettings settings, bool left, bool palm, ref float rise)
        {
            support.LastPlantPosition = Carry(support.LastPlantPosition,input);
            support.LiftoffPoint = Carry(support.LiftoffPoint,input);
            support.LandingTarget = Carry(support.LandingTarget,input);
            bool three = crawl.DutyFactor >= ThreeSupportDuty - 1e-4f;
            float duty = three ? ThreeSupportDuty : Duty(false, palm);
            bool swing = phase >= duty;
            bool replan = false;
            if (palm && support.Planted != 0 && advance > 1e-8f)
            {
                var limb = left ? body.LeftArm : body.RightArm;
                float3 wrist = support.LastPlantPosition+input.GroundNormal*CrawlContact.PalmDepth(limb, body, settings);
                float remaining = math.min(math.max(0,duty-phase)*input.DeltaTime/advance,
                    math.max(0,duty-phase)/duty*NominalStanceSeconds(body, settings, input, duty, crawl.Stride));
                // Release only at the physical limit: a near-straight arm (elbow up to ~170 deg) at
                // the end of stance is normal in crawling; the old margin lifted palms mid-stance.
                float radius = CrawlBodySolver.MaximumArmDistance(limb);
                replan = math.distance(wrist,PredictUpper(body,crawl,input,left,true,0)) > radius
                    || math.distance(wrist,PredictUpper(body,crawl,input,left,true,remaining)) > radius;
            }
            // A changed controller direction can invalidate a previously sound stance forecast, so a
            // palm may be due before its slot. Scheduled and reach liftoffs are both requests: they wait
            // (never dropped) until the remaining supports keep a stable base (StableAfterLift).
            if (support.Planted != 0 && (replan || (swing && support.Phase < duty)) && advance > 1e-8f)
                support.LiftPending = 1;
            if (support.Planted == 0) support.LiftPending = 0;
            if (support.Planted != 0 && support.LiftPending != 0 && advance > 1e-8f
                && StableAfterLift(crawl, input, left, palm))
            {
                support.LiftPending = 0;
                // Phase-locked resync: a delayed swing ends with its own slot (support phase wraps to
                // stance) so delays cannot cascade into the next support's slot, but never faster than
                // the shortest human crawl swing; an early (reach) swing keeps the normal span.
                float minimum = MinimumSwingSeconds * advance / math.max(input.DeltaTime, 1e-6f);
                support.SwingSpan = math.clamp(1f - phase, math.min(minimum, 1f - duty), 1f - duty);
                support.Planted = 0;
                support.LiftoffPoint = support.LastPlantPosition;
                support.LandingTarget = Project(Landing(body,crawl,settings,input,left,palm,support.SwingSpan),hit,input);
                support.SwingProgress = 0f;
                support.LiftoffNormal = support.Normal;
            }
            if (support.Planted == 0)
            {
                // A stopped actor settles its lifted support rather than freezing above the floor.
                // Phase-driven, but never slower than the longest human swing: a slowing or stopped body
                // still sets its lifted support down instead of holding it in the air.
                support.SwingProgress = math.min(1f,support.SwingProgress
                    + math.max(advance/math.max(support.SwingSpan, 1e-4f), input.DeltaTime/MaximumSwingSeconds));
                float u = support.SwingProgress;
                // Like the legs (RetargetUntil), a palm stops re-planning late in its swing: a sudden yaw-rate
                // change (e.g. a stick flick) otherwise moved the target ~24 cm just before touchdown.
                if (palm && u < settings.RetargetUntil)
                    support.LandingTarget = Project(Landing(body,crawl,settings,input,left,true,(1f-u)*support.SwingSpan,hit),hit,input);
                // The host probes the landing target (one update late): the target settles onto the surface
                // found there. Knees never re-plan, so without this a knee kept the height of the plane it
                // was planned on and landed a whole step above a lower tread.
                else if (hit.Valid != 0) support.LandingTarget = Project(support.LandingTarget,hit,input);
                // The probe at the landing already tells whether this swing crosses stair edges.
                ObserveRise(support, hit, body, input, left, ref rise);
                if (!palm && u < settings.RetargetUntil)
                    ShiftKneeLanding(ref support, hit, left ? input.LeftKneeFrontHit : input.RightKneeFrontHit,
                        left ? input.LeftShinProfile : input.RightShinProfile, body, input, left, ref rise);
                float3 chord = math.lerp(support.LiftoffPoint,support.LandingTarget,GaitMath.SmootherStep(u));
                support.ContactPosition = chord + support.Normal*(math.sin(math.PI*u)*lift)
                    + SwingClearance(chord,u,support,hit,input);
                if (u >= 1f)
                {
                    support.LastPlantPosition = support.LandingTarget;
                    support.ContactPosition = support.LastPlantPosition;
                    support.Planted = 1;
                    support.StepCount++;
                }
            }
            else support.ContactPosition = support.LastPlantPosition;
            // Rising per-support surfaces win over an old floor anchor; never emit a penetrating support.
            float3 projected = Project(support.ContactPosition,hit,input);
            float3 normal = hit.Valid != 0 ? math.normalizesafe(hit.Normal,input.GroundNormal) : input.GroundNormal;
            if (math.dot(support.ContactPosition-projected,normal)<0f)
            {
                support.ContactPosition = projected;
                if (support.Planted != 0) support.LastPlantPosition = projected;
            }
            support.Normal = normal;
            support.Phase = phase;
        }

        // A landing on a level surface at another level than the liftoff crosses stair edges.
        private static void ObserveRise(in UHPAFootGaitState support, in UHPAGroundHit hit, in UHPABodyData body,
            in UHPAGaitInput input, bool left, ref float rise)
        {
            float3 level = math.rotate(input.RootRotation, new float3(0, 1, 0));
            float climbed = math.abs(math.dot(support.LandingTarget - support.LiftoffPoint, level));
            if (hit.Valid != 0 && math.dot(math.normalizesafe(hit.Normal, level), level) > LevelTreadCosine
                && math.length(hit.Point - support.LandingTarget) < CrawlContact.KneeFrontDistance(body.LeftLeg)
                && climbed > CrawlContact.RaisedEdge(left ? body.LeftLeg : body.RightLeg))
                rise = Smaller(rise, climbed);
        }

        private static float Smaller(float current, float candidate) => current > 0f ? math.min(current, candidate) : candidate;

        /// <summary>Surfaces within 5 deg of level count as treads (hypothesis).</summary>
        public const float LevelTreadCosine = .9961947f;
        /// <summary>Shortest stair stride as a fraction of the profile stride (hypothesis).</summary>
        public const float MinimumStrideFraction = .5f;

        /// <summary>
        /// Stairs, "one step at a time": people crawl up stairs on hands and knees moving each support
        /// up one step (Berger et al. 2007, parents' reports of 732 infants: hands and knees is the usual
        /// first ascent). The profile stride (0.8 L) crosses about two treads per swing, so knees on
        /// neighbouring treads sit up to two rises apart, beyond what the thighs and pelvis can absorb
        /// (headless harness: thigh length error 0.2, arm 1.4 of its limit at rise 0.4 L). On a flight the
        /// stride becomes one tread: the rise is the smallest level change a support landing crossed
        /// (StairRise) and the tread follows from the incline of the supports, tread = rise / tan(incline).
        /// The stride moves toward it over about half a cycle, so the phase rate stays continuous.
        /// </summary>
        private static void AdaptStride(ref UHPACrawlState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitInput input, float advance)
        {
            float nominal = settings.CrawlStrideFraction * math.max(body.MinimumLegReach, 1e-4f);
            float target = nominal;
            if (state.StairRise > 0f)
            {
                // The steeper of the supports' incline and the controller's ground plane (on a flight the plane
                // through the nosings, which the controller reaches before the supports have climbed).
                float3 normal = math.rotate(CrawlBodySolver.Incline(state, input), new float3(0, 1, 0));
                float3 ground = math.rotate(math.inverse(input.RootRotation), input.GroundNormal);
                float slope = math.max(math.abs(normal.z) / math.max(normal.y, 1e-3f), math.abs(ground.z) / math.max(ground.y, 1e-3f));
                if (slope > 1e-3f)
                    target = math.clamp(state.StairRise / slope, MinimumStrideFraction * nominal, nominal);
            }
            state.Stride += (target - state.Stride) * math.saturate(2f * advance);
        }

        /// <summary>
        /// Stairs: a knee lands on a tread clear of its edges, like a foot's sole (terrain §2). A raised
        /// surface just ahead (a riser the patella would roll into, KneeFrontPoint) moves the landing back
        /// by the probe distance; a raised surface at the first shin sample behind (a riser the shin would
        /// lie in when crawling down) moves it forward by that sample's distance. The edge lies somewhere
        /// within the probe distance, so the shift clears it whatever its position. The probes answer for
        /// the target they were taken at (the host is one update late): only probes at the current
        /// target count, so one result moves a landing once, and a tread too short for both stays put.
        /// </summary>
        private static void ShiftKneeLanding(ref UHPAFootGaitState knee, in UHPAGroundHit hit, in UHPAGroundHit front,
            in UHPAShinProfile shin, in UHPABodyData body, in UHPAGaitInput input, bool left, ref float rise)
        {
            if (hit.Valid == 0) return;
            var leg = left ? body.LeftLeg : body.RightLeg;
            float frontDistance = CrawlContact.KneeFrontDistance(leg);
            float3 target = knee.LandingTarget;
            float3 forward = math.rotate(input.RootRotation, new float3(0, 0, 1));
            float3 normal = math.normalizesafe(hit.Normal, input.GroundNormal);
            float3 Horizontal(float3 v) => v - normal * math.dot(v, normal);
            if (math.length(Horizontal(hit.Point - target)) > .25f * frontDistance) return;
            float edge = CrawlContact.RaisedEdge(leg);
            bool ahead = front.Valid != 0 && math.dot(front.Point - target, normal) > edge
                && math.length(Horizontal(front.Point - CrawlContact.KneeFrontPoint(target, input.RootRotation, leg))) < .25f * frontDistance;
            float3 behindPoint = CrawlContact.ShinSamplePoint(target, input.RootRotation, leg, 0);
            bool behind = shin.Valid != 0 && math.dot(shin.PointA - target, normal) > edge
                && math.length(Horizontal(shin.PointA - behindPoint)) < .25f * frontDistance;
            // A riser right ahead of or behind a level landing is one step: the stair rise (AdaptStride).
            if (math.dot(normal, math.rotate(input.RootRotation, new float3(0, 1, 0))) > LevelTreadCosine)
            {
                if (ahead) rise = Smaller(rise, math.dot(front.Point - target, normal));
                if (behind) rise = Smaller(rise, math.dot(shin.PointA - target, normal));
            }
            if (ahead == behind) return;
            float3 direction = math.normalizesafe(Horizontal(forward), forward);
            knee.LandingTarget = ahead ? target - direction * frontDistance
                : target + direction * math.length(Horizontal(behindPoint - target));
        }

        /// <summary>Distance beyond the leading support at which the host probes ahead (hypothesis: covers a
        /// host braking from crawl speed, ~0.1 L, plus the support's own length).</summary>
        public const float AheadMarginFraction = .25f;
        /// <summary>A drop at least this deep (fraction of L, ~a 13 cm riser on an adult) is a step down the crawl
        /// backs down feet first (hypothesis; lower kerbs are crawled over head first).</summary>
        public const float DescendDropFraction = .15f;

        private static float3 Horizontal(float3 v, quaternion root)
        {
            float3 up = math.rotate(root, new float3(0, 1, 0));
            return math.normalizesafe(v - up * math.dot(v, up), float3.zero);
        }

        private static float3 Target(in UHPAFootGaitState s) => s.Planted != 0 ? s.ContactPosition : s.LandingTarget;

        /// <summary>
        /// Travel direction, backward weight and the feet-first descent. People crawl up stairs on hands and
        /// knees but usually turn round and go down backward, feet first (Berger, Theuring & Adolph 2007; Adolph
        /// 1997: infants back down steep slopes). The host probes ahead of the leading support along the travel
        /// (AheadPoint); a level tread there lower than that support by DescendDropFraction is a flight going
        /// down, and the crawl asks the host to face uphill (UHPAGaitOutput.CrawlDescendBackward). It ends when
        /// no drop is ahead and every support rests on one level (the floor below), or when the travel turns
        /// back up the flight (a step up ahead: climbing again, head first). The backward weight follows the sign of the
        /// travel against the facing over half a cycle, so the phase offsets and knee placement stay continuous.
        /// </summary>
        private static void UpdateTravel(ref UHPACrawlState state, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitInput input, float advance)
        {
            float L = math.max(body.MinimumLegReach, 1e-4f);
            float3 up = math.rotate(input.RootRotation, new float3(0, 1, 0));
            float3 forward = Horizontal(math.rotate(input.RootRotation, new float3(0, 0, 1)), input.RootRotation);
            float3 velocity = input.ActualVelocity - input.SupportVelocity;
            velocity -= up * math.dot(velocity, up);
            bool moving = math.length(velocity) > .1f * SpeedCap(body, settings, input);
            if (moving) state.TravelDirection = math.normalize(velocity);
            float target = math.dot(state.TravelDirection, forward) < 0f ? 1f : 0f;
            if (moving) state.Backward += (target - state.Backward) * math.saturate(2f * advance);
            // Leading support along the travel (any, landing targets included) and the levels of the planted
            // supports (a landing target may still lie on the controller's plane above its tread).
            float lead = float.MinValue, low = float.MaxValue, high = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                if (k == 0 && input.LeftHandHeld != 0 || k == 1 && input.RightHandHeld != 0
                    || k == 2 && LegMissing(input, true) || k == 3 && LegMissing(input, false)) continue;
                var support = k == 0 ? state.LeftPalm : k == 1 ? state.RightPalm : k == 2 ? state.LeftKnee : state.RightKnee;
                lead = math.max(lead, math.dot(Target(support) - input.RootPosition, state.TravelDirection));
                if (support.Planted == 0) continue;
                float height = math.dot(support.ContactPosition, up);
                low = math.min(low, height); high = math.max(high, height);
            }
            var ahead = input.CrawlAheadHit;
            bool tread = ahead.Valid != 0 && low <= high && math.dot(math.normalizesafe(ahead.Normal, up), up) > LevelTreadCosine;
            float aheadHeight = math.dot(ahead.Point, up);
            // Below every planted support: a step down (mid-ascent the tread ahead is above the knees behind).
            bool drop = tread && low - aheadHeight > DescendDropFraction * L;
            bool rise = tread && aheadHeight - high > DescendDropFraction * L;
            bool level = low <= high && high - low <= CrawlContact.RaisedEdge(body.LeftLeg) + CrawlContact.RaisedEdge(body.RightLeg);
            if (moving)
            {
                if (state.DescendBackward == 0 && drop) state.DescendBackward = 1;
                else if (state.DescendBackward != 0 && !drop && (level || rise))
                    state.DescendBackward = 0;
            }
            // While descending the probe distance does not shrink: turning round on the landing brings the knees
            // (near the root) to the front, and a probe that followed them back onto the landing ended the descent.
            float distance = math.max(lead, 0f) + AheadMarginFraction * L;
            state.AheadDistance = state.DescendBackward != 0 ? math.max(state.AheadDistance, distance) : distance;
            state.AheadPoint = input.RootPosition + state.TravelDirection * state.AheadDistance;
        }

        /// <summary>
        /// Speed cap on a flight. Crawl swing time hardly changes with speed (Righetti et al. 2015) and stair
        /// walking keeps its gait timing across inclinations (Riener, Rabuffetti & Frigo 2002), so the cadence is
        /// held (UHPAGaitSettings.CrawlStairCadenceFraction, default 1, hypothesis) and speed = cadence x stride
        /// falls with the stride, which on a flight is one tread (AdaptStride): factor = cadence fraction x stair
        /// stride / profile stride, e.g. 0.45 L treads: 0.45 / 0.8 = 0.56. Continuous, 1 off stairs.
        /// </summary>
        public static float StairSpeedFactor(in UHPACrawlState state, in UHPABodyData body, in UHPAGaitSettings settings)
        {
            float nominal = settings.CrawlStrideFraction * math.max(body.MinimumLegReach, 1e-4f);
            if (state.Initialized == 0 || state.Stride <= 0f) return 1f;
            float ratio = math.saturate(state.Stride / nominal);
            float cadence = settings.CrawlStairCadenceFraction > 0f ? settings.CrawlStairCadenceFraction : 1f;
            float onFlight = math.saturate((1f - ratio) / math.max(1f - MinimumStrideFraction, 1e-3f));
            return ratio * math.lerp(1f, cadence, onFlight);
        }

        /// <summary>
        /// While the crawl asks to face uphill for a feet-first descent, the cap holds the actor until it has
        /// turned: 0 beyond 60 deg from the requested facing, full within 20 deg (hypothesis), so it turns on
        /// the landing instead of sliding over the edge sideways.
        /// </summary>
        public static float FacingSpeedFactor(in UHPACrawlState state, in UHPAGaitInput input)
        {
            if (state.DescendBackward == 0) return 1f;
            float3 forward = Horizontal(math.rotate(input.RootRotation, new float3(0, 0, 1)), input.RootRotation);
            return math.smoothstep(.5f, .9396926f, math.dot(forward, -state.TravelDirection));
        }

        /// <summary>
        /// StepClearance, and also over the surfaces the swing leaves and lands on: the chord is raised to the
        /// plane of its liftoff surface and of its landing surface with the same envelope. On a flight these are
        /// two level treads, so the support clears the nosing between them even where the controller's plane is
        /// the floor (the first and last step: a palm backing down off the bottom tread cut 0.06-0.16 L into
        /// it). On flat ground and slopes both planes contain the chord and nothing changes.
        /// </summary>
        private static float3 SwingClearance(float3 chord, float progress, in UHPAFootGaitState support,
            in UHPAGroundHit landing, in UHPAGaitInput input)
        {
            float3 best = input.GroundNormal * StepClearance(chord, progress, input);
            float envelope = GaitMath.SmootherStep(math.saturate(3f * math.sin(math.PI * math.saturate(progress))));
            float3 liftNormal = math.normalizesafe(support.LiftoffNormal, input.GroundNormal);
            float below = -math.dot(chord - support.LiftoffPoint, liftNormal) * envelope;
            if (below > math.length(best)) best = liftNormal * below;
            if (landing.Valid != 0)
            {
                float3 landNormal = math.normalizesafe(landing.Normal, input.GroundNormal);
                below = -math.dot(chord - support.LandingTarget, landNormal) * envelope;
                if (below > math.length(best)) best = landNormal * below;
            }
            return best;
        }

        /// <summary>
        /// Lift that keeps a swing over the edges between two different surfaces. The controller rides a
        /// stair flight on the plane through its nosings (the root ground plane), and every nosing lies on
        /// that plane, so a chord below it is raised up to it: the support rises almost vertically off its
        /// tread, crosses at the nosing plane (plus the normal lift arc) and drops onto the next tread. On
        /// flat ground and slopes the chord lies on the root plane and nothing changes. The envelope reaches
        /// full height within the first and last ~11% of the swing, while the smoother-step chord has moved
        /// only ~1% of its length.
        /// </summary>
        public static float StepClearance(float3 chord, float progress, in UHPAGaitInput input)
        {
            float below = -math.dot(chord - input.GroundPoint, input.GroundNormal);
            if (below <= 0f) return 0f;
            return below * GaitMath.SmootherStep(math.saturate(3f * math.sin(math.PI * math.saturate(progress))));
        }

        // Legged-robot and procedural multi-leg practice: a limb lifts only while its neighbours carry
        // the body. Four supports: what stays planted must include a diagonal pair (palm with the
        // opposite knee), the base of the diagonal-couplet crawl; this forbids both palms, or a palm
        // and its same-side knee, in the air together. With one hand held the free palm and both knees
        // swing one at a time, so the other two available supports must be planted.
        private static bool StableAfterLift(in UHPACrawlState crawl, in UHPAGaitInput input, bool left, bool palm)
        {
            bool lh = crawl.LeftPalm.Planted != 0 && !(palm && left);
            bool rh = crawl.RightPalm.Planted != 0 && !(palm && !left);
            bool lk = crawl.LeftKnee.Planted != 0 && !(!palm && left);
            bool rk = crawl.RightKnee.Planted != 0 && !(!palm && !left);
            if (input.LeftLegMissing != 0 || input.RightLegMissing != 0)
            {
                // Every remaining support but the one lifting must carry the body.
                bool ok = true;
                if (input.LeftHandHeld == 0) ok &= lh || palm && left;
                if (input.RightHandHeld == 0) ok &= rh || palm && !left;
                if (input.LeftLegMissing == 0) ok &= lk || !palm && left;
                if (input.RightLegMissing == 0) ok &= rk || !palm && !left;
                return ok;
            }
            if (input.LeftHandHeld != 0 || input.RightHandHeld != 0)
            {
                bool freePalm = input.LeftHandHeld != 0 ? rh : lh;
                return (palm || freePalm) && (!palm && left || lk) && (!palm && !left || rk);
            }
            return (lh && rk) || (rh && lk);
        }

        internal static float KneeRoll(in UHPACrawlState state, in UHPAFootGaitState knee, in UHPALimbData leg)
        {
            // Backward the thigh sweeps back over the knee, so the stance roll runs from the limit to the cap.
            float limit = CrawlContact.KneeRollFraction * leg.LowerLength;
            float roll = CrawlContact.KneeRoll(knee, state.DutyFactor, limit);
            return math.lerp(roll, limit - roll, state.Backward);
        }

        /// <summary>Scheduled roll as a root-frame offset along the ground (same direction as the IK).</summary>
        internal static float3 KneeRollOffset(in UHPACrawlState state, in UHPAFootGaitState knee, in UHPALimbData leg, in UHPAGaitInput input)
        {
            // Along the knee's own surface (a level tread on a stair flight, not the plane through the nosings).
            float3 surface = math.lengthsq(knee.Normal) > 1e-8f ? knee.Normal : input.GroundNormal;
            float3 normal = math.normalizesafe(math.rotate(math.inverse(input.RootRotation), surface), new float3(0, 1, 0));
            CrawlContact.KneelingFoot(leg, out _, out float3 trailing);
            return CrawlContact.RollDirection(trailing, normal) * KneeRoll(state, knee, leg);
        }

        private static UHPAFootGaitOutput Contact(in UHPAFootGaitState support) => new UHPAFootGaitOutput
        {
            Position = support.ContactPosition,
            ContactPosition = support.ContactPosition,
            Rotation = quaternion.identity,
            Planted = support.Planted,
            Weight = 1f
        };
    }
}
