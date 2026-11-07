using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Healthy four/three support crawl; contact anchors live in world metres.</summary>
    public static class CrawlCycle
    {
        public const float DutyFactor = .75f;

        public static float SpeedCap(in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
            => input.LeftHandHeld != 0 && input.RightHandHeld != 0 ? 0f
                : math.sqrt(settings.CrawlFroude * settings.Gravity * math.max(body.MinimumLegReach, 1e-4f))
                    * (input.LeftHandHeld != 0 || input.RightHandHeld != 0 ? settings.CrawlHeldSpeedFactor : 1f);

        // Indices are LH, RK, RH, LK. A missing hand consumes no swing slot.
        public static float PhaseForSupport(float phase, int supportIndex, bool threeSupports = false)
        {
            float offset = threeSupports ? (supportIndex == 3 ? 2f / 3f : supportIndex / 3f) : supportIndex * .25f;
            return math.frac(phase - offset + DutyFactor);
        }

        internal static void Integrate(ref UHPACrawlState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input)
        {
            bool allowed = input.CrawlRequested != 0 && !(input.LeftHandHeld != 0 && input.RightHandHeld != 0);
            float target = allowed ? 1f : 0f;
            state.Blend = math.clamp(state.Blend + (allowed ? 1f : -1f)
                * input.DeltaTime / settings.CrawlTransitionSeconds, 0f, 1f);
            if (state.Blend == 0f && target == 0f) { state.Initialized = 0; return; }
            state.Stride = settings.CrawlStrideFraction * math.max(body.MinimumLegReach, 1e-4f);
            state.DutyFactor = DutyFactor;
            if (state.Initialized == 0)
            {
                state.Initialized = 1;
                state.Phase = 0f;
                Seed(ref state.LeftPalm, Landing(body,state,settings,input,true,true,0f), input.LeftPalmGroundHit, input);
                Seed(ref state.RightPalm, Landing(body,state,settings,input,false,true,0f), input.RightPalmGroundHit, input);
                Seed(ref state.LeftKnee, Nominal(body, input, true, false), input.LeftGroundHit, input);
                Seed(ref state.RightKnee, Nominal(body, input, false, false), input.RightGroundHit, input);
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
                state.PreviousRootPosition = input.RootPosition;
                return;
            }
            state.Phase = math.frac(state.Phase + advance);
            bool three = input.LeftHandHeld != 0 || input.RightHandHeld != 0;
            float lift = .035f * body.MinimumLegReach;
            Update(ref state.RightKnee, Nominal(body,input,false,false),input.RightGroundHit,
                PhaseForSupport(state.Phase,1,three),advance,lift,input,body,state,settings,false,false);
            Update(ref state.LeftKnee, Nominal(body,input,true,false),input.LeftGroundHit,
                PhaseForSupport(state.Phase,3,three),advance,lift,input,body,state,settings,true,false);
            Update(ref state.LeftPalm, Nominal(body,input,true,true), input.LeftPalmGroundHit,
                PhaseForSupport(state.Phase, input.LeftHandHeld != 0 ? 2 : 0,three), advance, lift, input, body, state, settings, true, true);
            Update(ref state.RightPalm, Nominal(body,input,false,true), input.RightPalmGroundHit,
                PhaseForSupport(state.Phase, input.LeftHandHeld != 0 ? 0 : 2,three),advance,lift,input,body,state,settings,false,true);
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
            output.CrawlSpeedCap = SpeedCap(body,settings,input);
            float blend = GaitMath.SmootherStep(state.Blend);
            output.CrawlBlend = blend;
            if (blend <= 0f) return;
            output.LeftKnee = Contact(state.LeftKnee);
            output.RightKnee = Contact(state.RightKnee);
            output.LeftPalm = Contact(state.LeftPalm);
            output.RightPalm = Contact(state.RightPalm);
            output.LeftPalm.Weight = input.LeftHandHeld != 0 ? 0f : 1f;
            output.RightPalm.Weight = input.RightHandHeld != 0 ? 0f : 1f;
            float3 normal = input.GroundNormal;
            float supportHeight = math.dot((state.LeftKnee.ContactPosition + state.RightKnee.ContactPosition) * .5f
                - input.RootPosition, normal);
            float hipHeight = math.min(.5f * body.MinimumLegReach,
                math.min(body.LeftLeg.UpperLength, body.RightLeg.UpperLength) * .86f);
            float3 offset = new float3(0,supportHeight + hipHeight - body.HipsReference.y,0);
            ConstrainPelvis(ref offset, state, body, input);
            output.PelvisOffsetInRoot = math.lerp(output.PelvisOffsetInRoot,offset,blend);
            output.PelvisRotation = math.slerp(output.PelvisRotation,quaternion.RotateX(math.radians(72f)),blend);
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


        // Knees constrain the middle joint, so thigh lengths (rather than total leg reach) bound the pelvis.
        private static void ConstrainPelvis(ref float3 offset, in UHPACrawlState state,
            in UHPABodyData body, in UHPAGaitInput input)
        {
            quaternion inverse = math.inverse(input.RootRotation);
            quaternion pitch = quaternion.RotateX(math.radians(72f));
            float3 left = math.rotate(inverse,KneeBase(state.LeftKnee)-input.RootPosition)
                - CrawlContact.KneeOffset(new float3(0,0,-1), math.rotate(inverse,input.GroundNormal), body.LeftLeg.MiddleContactDepth)
                - math.rotate(pitch,body.LeftLeg.UpperReference-body.HipsReference);
            float3 right = math.rotate(inverse,KneeBase(state.RightKnee)-input.RootPosition)
                - CrawlContact.KneeOffset(new float3(0,0,-1), math.rotate(inverse,input.GroundNormal), body.RightLeg.MiddleContactDepth)
                - math.rotate(pitch,body.RightLeg.UpperReference-body.HipsReference);
            float lr = math.sqrt(math.max(0f,body.LeftLeg.UpperLength*body.LeftLeg.UpperLength
                - ((body.HipsReference.x-left.x)*(body.HipsReference.x-left.x))));
            float rr = math.sqrt(math.max(0f,body.RightLeg.UpperLength*body.RightLeg.UpperLength
                - ((body.HipsReference.x-right.x)*(body.HipsReference.x-right.x))));
            float2 a = left.yz, b = right.yz;
            // Rigid thighs on floor knees put the hip joints on two circles. The swinging knee
            // contributes its ground-level swing path (continuous, zero velocity at liftoff and
            // landing), so the pelvis glides between double-support solutions instead of snapping
            // when a knee lifts or plants. Mid-swing that knee passes the planted one: the chord
            // direction becomes sub-millimetre noise and the exact intersection divides the radius
            // difference by a vanishing distance. Both chord terms are regularised there, but the
            // radius term only while a knee is airborne (fading to exact at landing): with nearly
            // vertical thighs a 1 mm radial error slides a planted knee by over a centimetre.
            float2 chord = b-a;
            float d2 = math.lengthsq(chord);
            float scale = .1f*.5f*(lr+rr);
            float airborne = math.max(SwingActivity(state.LeftKnee),SwingActivity(state.RightKnee));
            float asymmetry = 2f*math.abs(lr-rr);
            float radiusRegularised = 1f/(d2+asymmetry*asymmetry+airborne*scale*scale+1e-12f);
            float tiltRegularised = 1f/(d2+scale*scale);
            float2 up = new float2(1f,0f);
            float2 centre = .5f*(a+b)+chord*(.5f*(lr*lr-rr*rr)*radiusRegularised);
            float2 perpendicular = math.normalizesafe(up-chord*(math.dot(up,chord)*tiltRegularised),up);
            float2 solved = centre+perpendicular*math.sqrt(math.max(0f,
                .5f*(lr*lr-math.lengthsq(centre-a)+rr*rr-math.lengthsq(centre-b))));
            // The regularisation may only bend the airborne knee's constraint: the planted knee's
            // circle stays exact. At liftoff/landing the solution is already on both circles, so
            // this projection is a no-op there and keeps the pelvis continuous.
            bool leftPlanted = state.LeftKnee.Planted != 0, rightPlanted = state.RightKnee.Planted != 0;
            if (leftPlanted && !rightPlanted) solved = a+math.normalizesafe(solved-a,up)*lr;
            else if (rightPlanted && !leftPlanted) solved = b+math.normalizesafe(solved-b,up)*rr;
            offset.y = solved.x-body.HipsReference.y;
            offset.z = solved.y-body.HipsReference.z;
        }

        private static float SwingActivity(in UHPAFootGaitState knee)
        {
            if (knee.Planted != 0) return 0f;
            float s = math.sin(math.PI*math.saturate(knee.SwingProgress));
            return s*s;
        }

        // Ground-level knee point: the planted anchor, or the swing path without its lift arc.
        private static float3 KneeBase(in UHPAFootGaitState knee) => knee.Planted != 0
            ? knee.LastPlantPosition
            : math.lerp(knee.LiftoffPoint, knee.LandingTarget, GaitMath.SmootherStep(knee.SwingProgress));

        public static float TurningRadius(in UHPABodyData body)
            => math.max(GaitMath.HipWidth(body)*.5f, math.max(math.length(body.CrawlLeftShoulderOffset.xz),
                math.length(body.CrawlRightShoulderOffset.xz)));

        public static float3 PredictUpper(in UHPABodyData body, in UHPACrawlState state,
            in UHPAGaitInput input, bool left, bool palm, float seconds)
        {
            float height = math.min(.5f*body.MinimumLegReach,math.min(body.LeftLeg.UpperLength,body.RightLeg.UpperLength)*.86f);
            float3 offset = new float3(0,height-body.HipsReference.y,0);
            // Knees are planned from the root-anchored hip: the pelvis is derived from the knees,
            // so planning knees from that pelvis would feed back and drift away from the root.
            if (palm && (state.LeftKnee.Planted != 0 || state.RightKnee.Planted != 0))
                ConstrainPelvis(ref offset,state,body,input);
            float3 upper = palm ? (left ? body.CrawlLeftShoulderOffset : body.CrawlRightShoulderOffset)
                : math.rotate(quaternion.RotateX(math.radians(72)),
                    (left ? body.LeftLeg.UpperReference : body.RightLeg.UpperReference)-body.HipsReference);
            quaternion rotation = math.mul(input.RootRotation,quaternion.RotateY(
                (input.YawRate-input.SupportYawRate)*seconds));
            float3 velocity = GaitMath.Planar(input.ActualVelocity-input.SupportVelocity,input.GroundNormal);
            return input.RootPosition+velocity*seconds+math.rotate(rotation,body.HipsReference+offset+upper);
        }

        // The line segment of predicted upper joints lies in a convex reach ball. Yaw is sampled
        // as well; the reserved 3% reach margin covers the arcs between these short samples.
        public static float3 Landing(in UHPABodyData body, in UHPACrawlState state,
            in UHPAGaitSettings settings, in UHPAGaitInput input, bool left, bool palm, float swingPhase)
        {
            var limb = palm ? (left ? body.LeftArm : body.RightArm) : (left ? body.LeftLeg : body.RightLeg);
            float speed = math.length(GaitMath.Planar(input.ActualVelocity-input.SupportVelocity,input.GroundNormal));
            float rate = (speed+math.abs(input.YawRate-input.SupportYawRate)*TurningRadius(body))
                / math.max(state.Stride,settings.CrawlStrideFraction*body.MinimumLegReach);
            float swing = rate > 1e-5f ? swingPhase/rate : 0;
            float stance = rate > 1e-5f ? DutyFactor/rate : 0;
            float depth = palm ? settings.CrawlPalmOffsetFraction*body.MinimumLegReach : limb.MiddleContactDepth;
            float radius = .97f*(palm ? limb.Reach : limb.UpperLength);
            // Budget pose-dependent knee/pelvis motion in addition to root travel.
            radius = math.max(.1f*radius,radius-.04f*body.MinimumLegReach);
            float3 normal = input.GroundNormal;
            float3 start = PredictUpper(body,state,input,left,palm,swing)-normal*depth;
            float3 end = PredictUpper(body,state,input,left,palm,swing+stance)-normal*depth;
            float3 point = Project((start+end)*.5f,default,input);
            // Stack-backed prediction cache: no arrays, IK calls, or repeated pelvis forecasts
            // inside the small plane-disc intersection solve.
            var centres = new FixedList128Bytes<float3>();
            var radii = new FixedList64Bytes<float>();
            for (int sample=0;sample<=8;sample++)
            {
                float3 upper = PredictUpper(body,state,input,left,palm,swing+stance*sample/8f)-normal*depth;
                float altitude = math.dot(upper-input.GroundPoint,normal);
                centres.Add(upper-normal*altitude);
                radii.Add(math.sqrt(math.max(0,radius*radius-altitude*altitude)));
            }
            for (int pass=0;pass<8;pass++)
                for (int sample=0;sample<centres.Length;sample++)
                {
                    float3 delta = point-centres[sample];
                    float distance = math.length(delta);
                    if (distance>radii[sample]) point=centres[sample]+delta*(radii[sample]/math.max(distance,1e-6f));
                }
            return point;
        }

        private static float3 Nominal(in UHPABodyData body,in UHPAGaitInput input,bool left,bool palm)
        {
            var limb = palm ? (left ? body.LeftArm : body.RightArm) : (left ? body.LeftLeg : body.RightLeg);
            float3 local;
            if (palm)
            {
                // Horizontal torso puts shoulders ahead of the hips. Reuse measured shoulder spacing.
                local = new float3(limb.UpperReference.x,0,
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
            in UHPACrawlState crawl, in UHPAGaitSettings settings, bool left, bool palm)
        {
            support.LastPlantPosition = Carry(support.LastPlantPosition,input);
            support.LiftoffPoint = Carry(support.LiftoffPoint,input);
            support.LandingTarget = Carry(support.LandingTarget,input);
            bool swing = phase >= DutyFactor;
            bool replan = false;
            if (palm && support.Planted != 0 && advance > 1e-8f)
            {
                var limb = left ? body.LeftArm : body.RightArm;
                float3 wrist = support.LastPlantPosition+input.GroundNormal*(settings.CrawlPalmOffsetFraction*body.MinimumLegReach);
                float remaining = math.max(0,DutyFactor-phase)*input.DeltaTime/advance;
                float radius = .97f*limb.Reach-.04f*body.MinimumLegReach;
                replan = math.distance(wrist,PredictUpper(body,crawl,input,left,true,0)) > radius
                    || math.distance(wrist,PredictUpper(body,crawl,input,left,true,remaining)) > radius;
            }
            // A changed controller direction can invalidate a previously sound stance forecast.
            // Release that anchor before reach is exhausted; never drag a planted palm.
            if (support.Planted != 0 && (replan || (swing && support.Phase < DutyFactor)) && advance > 1e-8f)
            {
                support.Planted = 0;
                support.LiftoffPoint = support.LastPlantPosition;
                support.LandingTarget = Project(Landing(body,crawl,settings,input,left,palm,1f-DutyFactor),hit,input);
                support.SwingProgress = 0f;
            }
            if (support.Planted == 0)
            {
                // A stopped actor settles its lifted support rather than freezing above the floor.
                support.SwingProgress = math.min(1f,support.SwingProgress
                    + (advance > 1e-8f ? advance/(1f-DutyFactor) : input.DeltaTime/.15f));
                float u = support.SwingProgress;
                if (palm)
                    support.LandingTarget = Project(Landing(body,crawl,settings,input,left,true,(1f-u)*(1f-DutyFactor)),hit,input);
                support.ContactPosition = math.lerp(support.LiftoffPoint,support.LandingTarget,GaitMath.SmootherStep(u))
                    + support.Normal*(math.sin(math.PI*u)*lift);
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
