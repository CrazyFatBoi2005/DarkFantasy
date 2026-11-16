using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    public enum UHPAMantlePhase : byte { None, Reach, Rise, Transfer, Stand }

    /// <summary>One key of the mantle pelvis curve (hips bone, ledge frame): normalized time, depth from the
    /// face along Into, world height, and their rates per unit normalized time (cubic Hermite tangents).</summary>
    public struct UHPAMantleKey
    {
        public float T, Depth, Height, DepthRate, HeightRate;
    }

    /// <summary>Event times of a planned mantle, fractions of T (per height class; hypotheses).</summary>
    public struct UHPAMantleTimes
    {
        /// <summary>Palms set down on the top (end of the reach arc).</summary>
        public float HandPlant;
        /// <summary>Palms start to push off and let go.</summary>
        public float LeftRelease, RightRelease;
        /// <summary>Lead foot leaves the floor and lands on the top. Knee first: the knee lands at KneeOn, stays
        /// until KneeOff while the hips rise over it, and the foot lands at LeadOn.</summary>
        public float LeadOff, KneeOn, KneeOff, LeadOn;
        /// <summary>Trail foot pushes off the floor and lands on the top as the first walking step.</summary>
        public float TrailOff, TrailOn;
    }

    /// <summary>
    /// A planned mantle (terrain spec §6b), built once by <see cref="MantleCycle.TryPlan"/> from an allowed
    /// query result. Blittable; the controller keeps it and passes it every frame in
    /// <see cref="UHPAMantleCommand"/>. World metres; the ledge frame is Into (horizontal, into the ledge) and
    /// Right (along the edge); depths are signed distances from the face plane along Into.
    /// </summary>
    public struct UHPAMantlePlan
    {
        public byte Valid;
        public byte ReferenceDriven;
        public float ReferenceLegLength;
        /// <summary>Measured target bind hips, used to retarget floor stride to the actual hip sockets.</summary>
        public float3 ReferenceHipsReference;
        /// <summary>Source-FK grip span correction in signed ledge-lateral metres, left/right.</summary>
        public float2 ReferenceGripWidthDelta;
        /// <summary>Measured target bind segments for the actual Neck–Hips observable, independent
        /// of source metadata pitch. Neck uses the baked optional-Neck/Head fallback.</summary>
        public float3 ReferenceHipToSpine, ReferenceSpineToChest, ReferenceChestToNeck;
        /// <summary>Measured optional clavicle pivots/segments relative to the chest. Bounds include
        /// the existing contact margin; squared radii retain the analytic arm-circle precision.</summary>
        public float3 ReferenceLeftArmPivot, ReferenceRightArmPivot, ReferenceLeftArmSegment, ReferenceRightArmSegment;
        public double2 ReferenceArmMinimumSquared, ReferenceArmMaximumSquared;
        public float ReferenceLeftPalmDepth, ReferenceRightPalmDepth;
        public byte ReferenceArmClavicles;
        /// <summary>Explicit recenter clock anchors; zero retains legacy source timing for old plans.</summary>
        public float HandApexTime, LeadRiseTime, TrailRiseTime, LeadCrossTime, TrailCrossTime, WeightTransferTime, RecenterOffTime, RecenterOnTime;
        /// <summary>Measured first edge-hand interaction, before stable bilateral hand support.</summary>
        public float FirstHandContactTime;
        /// <summary>Measured walking-to-reach crop: I7f540 / I15f750.</summary>
        public float FootCaptureTime;
        /// <summary>Derived source-key right knee-pole adaptation, carried over captured main keys.</summary>
        public float PoleAnticipationStartTime, PoleAnticipationPeakTime, PoleAnticipationEndTime, RightPoleAnticipation;
        /// <summary>Canonical source-clock seconds and its positive C1 contact retiming map.</summary>
        public float SourceClockDuration, SourceClockFirstSeconds, SourceClockJoinSeconds, SourceClockScale;
        public float3 ReferenceLeadPlant;
        /// <summary>Actual calibrated first-right flat-sole depth fraction on top; not a mocap shoe-outline fraction.</summary>
        public float ReferenceLeadSupportFraction;
        public UHPAMantleReferencePoses ReferencePoses;
        /// <summary>First full-sole, unassisted standing landmark; the source follow-through ends at 1.</summary>
        public float StandingTime;
        public UHPAMantleClass Class;
        /// <summary>1 when the left leg leads (it reaches the top first).</summary>
        public byte LeadLeft;
        public byte LeftPalmUsed, RightPalmUsed;
        /// <summary>1 when the lead knee lands on the top before the foot (PullPress, and Press or StepUp when
        /// the body cannot set the foot on the top within the hip flexion limit).</summary>
        public byte KneeFirst;
        /// <summary>Whole pose-plan seconds: approach, profile contact-to-standing duration, and source follow-through.</summary>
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
        public float StartDepth, StandDepth, Lateral;
        /// <summary>Planar root velocity when the mantle starts and root speed along Into when it ends
        /// (m/s): the pelvis curve starts and ends with them, so a mantle from walking continues walking.</summary>
        public float3 StartVelocity;
        public float ExitSpeed;
        public float CapsuleRadius;
        /// <summary>Hips bone ahead of the root along the facing (bind root frame).</summary>
        public float HipsForward;
        public float3 LeftPalm, RightPalm;
        /// <summary>Sole contacts on the top where the lead and trail feet end.</summary>
        public float3 LeadLanding, TrailLanding;
        /// <summary>PullPress only: the lead knee on the top and the kneeling ankle behind it.</summary>
        public float3 KneePoint, KneelAnkle;
        /// <summary>World height of the hips bone when standing on the top.</summary>
        public float HipStandHeight;
        /// <summary>Pelvis curve: start, load-up low point, press lockout, slow creep, stand.</summary>
        public UHPAMantleKey Hip0, Hip1, Hip2, Hip3, Hip4;
        /// <summary>Peak trunk pitch (radians) and when it is reached.</summary>
        public float PeakPitch, PeakPitchTime;
        public UHPAMantleTimes Times;
    }

    /// <summary>Per-frame mantle command in <see cref="UHPAGaitInput"/>. Time is normalized (0..1) and owned
    /// by the controller. Active 0 after Time reached 1 finishes the mantle; earlier it aborts (both hand
    /// the pose back to the gait without a pop).</summary>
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
        public byte LegsCaptured;
        public float LegCaptureTime;
        public float3 WalkingHip, WalkingHipVelocity;
        public float3 LegStartHipOffset, LegStartHipVelocity;
        public quaternion LegStartPelvisRotation;
        /// <summary>1 → 0 after a finish or abort (palm release and inertialization window).</summary>
        public float BlendOut;
        public float3 StartLeftAnkle, StartRightAnkle;
        public float3 StartLeftPalm, StartRightPalm;
        public byte StartLeftPlanted, StartRightPlanted;
        public quaternion StartLeftRotation, StartRightRotation, StartPelvisRotation, StartHead;
        public float StartLean, StartCounterYaw;
        /// <summary>Actual minus planned hips at the start, and its rate per second: decays over the
        /// load-up (blend-in from the real start pose, as ALS does).</summary>
        public float3 StartHipOffset, StartHipVelocity;
        /// <summary>Where each foot is set for the push (ankle) and until when it travels there (0 = it
        /// stays where it was).</summary>
        public float3 SetLeftAnkle, SetRightAnkle;
        public quaternion SetLeftRotation, SetRightRotation;
        public float SetLeftStart, SetLeftEnd, SetRightStart, SetRightEnd;
        /// <summary>Inertialization after the mantle (Bollo, GDC 2018): pose offsets mantle − gait at the
        /// switch (the mantle pose extrapolated one frame by its last rates), decaying to zero as a critically
        /// damped spring. Pending until the first gait frame measures them.</summary>
        public byte InertiaPending;
        public float InertiaSeconds;
        public float3 InertiaLeftFoot, InertiaRightFoot;
        public float3 InertiaPelvis, InertiaPelvisRotation, InertiaHead, InertiaLeftFootRotation, InertiaRightFootRotation;
        public float InertiaLean;
        public float3 ExitLeftFoot, ExitRightFoot, ExitPelvis, ExitLeftFootRate, ExitRightFootRate, ExitPelvisRate;
        public float3 ExitLeftHandTarget, ExitRightHandTarget, ExitLeftElbowTarget, ExitRightElbowTarget;
        public float3 InertiaLeftHandTarget, InertiaRightHandTarget, InertiaLeftElbowTarget, InertiaRightElbowTarget;
        public quaternion ExitPelvisRotation, ExitHead, ExitLeftFootRotation, ExitRightFootRotation;
        public float ExitLean, ExitLeanRate;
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
        /// <summary>Total trunk pitch (radians): pelvis plus spine.</summary>
        public float Pitch;
        /// <summary>Weight (0..1, already faded with Blend) of the hinge knee bend: the knee on the front side
        /// of the hip-ankle line in the leg's hinge plane (<see cref="MantleCycle.KneeBend"/>) instead of the
        /// gait's forward hint.</summary>
        public float KneeHingeWeight;
        /// <summary>Recorded knee bend vectors in world space, used by the skeleton-agnostic two-bone IK.</summary>
        public float ReferenceBendWeight;
        public float3 LeftKneeHint, RightKneeHint;
        public float ReferenceLegBendWeight;
        /// <summary>Additional signed hinge on the final live chain, after source/base blending.</summary>
        public float LiveTorsoHinge;
    }

    /// <summary>
    /// Mantle (terrain spec §6b): the controller owns the root and moves it along <see cref="SampleRoot"/>
    /// with gravity off; the gait places pelvis, trunk, hands and feet.
    /// <para>Use: on the button press run <see cref="UHPAMantleProbes"/> (or <see cref="UHPAMantleQuery"/>);
    /// if allowed, <see cref="TryPlan"/>; then each frame advance t += dt / plan.Duration, put the root at
    /// SampleRoot(plan, t) and pass {Active = 1, Time = t, Plan} in UHPAGaitInput.Mantle. After t reaches 1
    /// pass Active = 0, give gravity back and keep moving at <see cref="UHPAMantlePlan.ExitSpeed"/> (or pass
    /// Active = 0 earlier to abort).</para>
    /// <para>Motion (sources: ALS mantle curves blended in from the actual start; Unreal GASP motion warping
    /// keeping the arc; parkour climb-up technique: feet under you, chest over the edge, press, foot up; Army
    /// obstacle notes: lead knee to the abdomen; Croft et al. 2019: momentum carried through; APEX: a short
    /// slowdown at the edge, not a freeze; Rosen GDC 2014: splines between key poses; Bollo GDC 2018:
    /// inertialization). One pelvis curve through key poses with continuous velocity, the root following it;
    /// the trunk pitches over the hands (pelvis 40 %, spine 60 %; from the knee drive on the spine takes all
    /// of it); the arms pull, turn over and lock out; the lead knee drives up within the hip flexion limit
    /// (AAOS 120°, profile) and clear of the trunk, the foot going onto the top only once the hips are high
    /// enough, else knee first; the trail leg stays bent and swings through as the first step. All
    /// numbers are hypotheses unless a source is named; sizes are fractions of the body height H and leg
    /// reach L.</para>
    /// </summary>
    public static class MantleCycle
    {
        /// <summary>Phase boundaries reported in the output (every class has its palms planted by ReachEnd).</summary>
        public const float ReachEnd = .18f, RiseEnd = .5f, TransferEnd = .72f;
        /// <summary>Trunk pitch split: the spine takes this share, the pelvis the rest (outside the lead knee
        /// drive, see <see cref="PelvisShareAt"/>).</summary>
        public const float SpinePitchShare = .6f;
        /// <summary>Planning margin under the hip flexion limit (degrees): the runtime pose differs a little
        /// from the planned one (start blend, palm reach pitch).</summary>
        public const float FlexionMarginDegrees = 4f;
        public const float MaximumPitchDegrees = 55f;
        /// <summary>Shoulder-wrist distance at the press lockout, fraction of the arm's maximum.</summary>
        public const float LockoutFraction = .97f;
        /// <summary>Palm push-off and release, fraction of T.</summary>
        public const float ReleaseSpan = .1f;
        /// <summary>Inertialization half-life after the mantle (seconds) and the window it runs in.</summary>
        public const float InertiaHalfLife = .09f, BlendOutSeconds = .45f;
        /// <summary>Feet clear the edge by this much while they swing over it (fraction of L).</summary>
        public const float EdgeClearanceFraction = .07f;
        /// <summary>Trail leg tuck: hip-to-ankle distance (fraction of L; about 100° knee flexion) and how far
        /// back of straight down the ankle hangs (degrees; the wall keeps it off the face).</summary>
        public const float TuckLegFraction = .62f, TuckBackDegrees = 0f;
        /// <summary>Knee first: the kneeling shin hangs this far below horizontal down the face (degrees;
        /// hypothesis).</summary>
        public const float KneelShinDegrees = 50f;
        /// <summary>Closest a free ankle comes to its hip joint (fraction of L; knee flexion about 145°, heel to the buttock).</summary>
        public const float MinimumLegFraction = .3f;

        public static UHPAMantlePhase PhaseAt(float t)
            => t < ReachEnd ? UHPAMantlePhase.Reach : t < RiseEnd ? UHPAMantlePhase.Rise
                : t < TransferEnd ? UHPAMantlePhase.Transfer : UHPAMantlePhase.Stand;

        /// <summary>T = k·√(L/g) + c·Δh/L, seconds.</summary>
        /// <summary>Nominal approach plus configured contact-to-standing time, before the planned
        /// clip adds its measured follow-through after the standing landmark. Use plan.Duration to play it.</summary>
        public static float Duration(in UHPABodyData body, in UHPAGaitSettings s, float height)
        {
            return MantleReference.Duration(body, s, height);
        }

        internal static float S(float u) => GaitMath.SmootherStep(u);

        /// <summary>Shoulder joint in the root frame for a hips bone at hipsInRoot, pelvis rotation and
        /// torso rotation (spine and chest each take half when there is a chest, as the motion source
        /// applies it; the torso offsets act after the pelvis).</summary>
        public static float3 ShoulderInRoot(in UHPABodyData body, in UHPALimbData arm, float3 hipsInRoot,
            quaternion pelvis, quaternion torso)
        {
            float3 spine = hipsInRoot + math.rotate(pelvis, body.SpineReference - body.HipsReference);
            quaternion half = math.slerp(quaternion.identity, torso, .5f);
            float3 chest = spine + math.rotate(math.mul(half, pelvis), body.ChestReference - body.SpineReference);
            return chest + math.rotate(math.mul(torso, pelvis), arm.UpperReference - body.ChestReference);
        }

        /// <summary>Pelvis and torso rotations for a total trunk pitch (radians) and the pelvis share of it.</summary>
        public static void SplitPitch(float pitch, float pelvisShare, out quaternion pelvis, out float lean)
        {
            lean = (1f - pelvisShare) * pitch;
            pelvis = quaternion.RotateX(pitch - lean);
        }

        /// <summary>Pelvis share of the trunk pitch at t: 1 − SpinePitchShare, and none while the lead knee
        /// drives up, lands and stands (in deep hip flexion the pelvis tilts back and the lumbar spine takes the
        /// pitch; otherwise the forward-tilted pelvis would spend the lead hip's flexion range).</summary>
        public static float PelvisShareAt(in UHPAMantlePlan plan, float t)
        {
            if (plan.ReferenceDriven != 0)
            {
                var pose = MantleReference.Sample(plan, t);
                return math.abs(pose.Pitch) < 1e-5f ? 0f : pose.PelvisPitch / pose.Pitch;
            }
            var times = plan.Times;
            // From the knee drive on (by the end the pitch is gone and the share no longer matters); a
            // step-up brace keeps the tilt that lets the hand reach the top until the palm lets go.
            float start = times.LeadOff - .1f;
            if (plan.Class == UHPAMantleClass.StepUp && (plan.LeftPalmUsed | plan.RightPalmUsed) != 0)
                start = math.max(start, math.min(plan.LeftPalmUsed != 0 ? times.LeftRelease : 1f, plan.RightPalmUsed != 0 ? times.RightRelease : 1f) - .05f);
            return (1f - SpinePitchShare) * (1f - S((t - start) / .16f));
        }

        // Shoulder (world) for a hips bone at hips (world), facing rotation, pelvis base, total pitch and the
        // pelvis share of it.
        internal static float3 Shoulder(in UHPABodyData body, in UHPALimbData arm, float3 hips, quaternion facing,
            quaternion pelvisBase, float pitch, float pelvisShare)
        {
            SplitPitch(pitch, pelvisShare, out var pelvis, out float lean);
            return hips + math.rotate(facing, ShoulderInRoot(body, arm, float3.zero, math.mul(pelvis, pelvisBase),
                quaternion.RotateX(lean)));
        }

        /// <summary>Knee of the two-bone leg IK (as BurstTwoSegmentSolver places it): in the plane of the
        /// hip-ankle line and the bend direction (world), on the bend side.</summary>
        public static float3 KneePoint(in UHPALimbData leg, float3 joint, float3 ankle, float3 bend)
        {
            float a = leg.UpperLength, b = leg.LowerLength;
            float3 delta = ankle - joint;
            float d = math.length(delta);
            float3 forward = d > 1e-6f ? delta / d : new float3(0, -1, 0);
            d = math.clamp(d, math.abs(a - b) + 1e-5f, a + b);
            float3 side = math.normalizesafe(bend - forward * math.dot(bend, forward), new float3(0, 0, 1));
            float projection = (d * d + a * a - b * b) / (2f * d);
            return joint + forward * projection + side * math.sqrt(math.max(0f, a * a - projection * projection));
        }

        /// <summary>Knee bend direction (world) of a leg reaching along reach from a pelvis with world rotation
        /// pelvis: the hip-ankle line turned a quarter turn forward about the knee's hinge axis (the bind
        /// pose's bend direction crossed with its hip-ankle line, carried by the pelvis). The knee then stays on
        /// the front side of the hip-ankle line wherever the ankle goes in the leg plane (in front, under or
        /// behind the hip), with no direction where the bend is undefined. A fixed hint is not: projected on
        /// the plane across the leg, it vanishes when the ankle lies along it and the knee swaps sides (the
        /// two-bone IK solution flips) when the ankle passes it.</summary>
        public static float3 KneeBend(in UHPALimbData leg, float3 reach, quaternion pelvis)
        {
            return math.normalizesafe(math.cross(reach, KneeHinge(leg, pelvis)), math.rotate(pelvis, leg.BendDirectionInRoot));
        }

        /// <summary>The knee's hinge axis (world) under a pelvis with world rotation pelvis: the bind pose's bend
        /// direction crossed with its hip-ankle line.</summary>
        public static float3 KneeHinge(in UHPALimbData leg, quaternion pelvis)
        {
            float3 bindReach = leg.EndReference - leg.UpperReference;
            return math.rotate(pelvis, math.normalizesafe(math.cross(leg.BendDirectionInRoot, bindReach), new float3(1, 0, 0)));
        }

        /// <summary>A free ankle between near and far (metres) from its hip joint. Too far: pulled in along the
        /// hip-ankle line. Too near: pushed out within the leg plane (across the hinge axis, see
        /// <see cref="KneeBend"/>) keeping the sideways offset, so an ankle passing close by the hip does not
        /// fly out sideways (the leg folded across under the pelvis) as a plain radial push would make it.</summary>
        public static float3 KeepLegSpan(in UHPALimbData leg, float3 joint, quaternion pelvis, float3 ankle, float near, float far)
        {
            float3 d = ankle - joint;
            float span = math.length(d);
            if (span > far) return joint + d * (far / span);
            if (span >= near) return ankle;
            float3 hinge = KneeHinge(leg, pelvis);
            // The sideways part stays, up to half the radius (30° off the leg plane), so the plane part keeps
            // most of the radius and its direction stays defined.
            float side = math.clamp(math.dot(d, hinge), -.5f * near, .5f * near);
            float3 planar = d - hinge * math.dot(d, hinge);
            float length = math.length(planar);
            // Straight down the pelvis when the ankle sits on the hinge axis itself (no plane direction).
            float3 direction = length > 1e-6f ? planar / length
                : math.rotate(pelvis, math.normalizesafe(leg.EndReference - leg.UpperReference, new float3(0, -1, 0)));
            return joint + hinge * side + direction * math.sqrt(near * near - side * side);
        }

        /// <summary>Hip flexion (degrees) of a thigh direction (world) against the pelvis (world rotation): the
        /// thigh's angle forward of the pelvis down axis in the pelvis sagittal plane, less the bind pose's.
        /// 0 standing, 90 thigh forward, over 180 thigh past the trunk.</summary>
        public static float HipFlexion(in UHPALimbData leg, float3 thigh, quaternion pelvis)
        {
            float3 local = math.rotate(math.inverse(pelvis), thigh);
            float3 bind = leg.MiddleReference - leg.UpperReference;
            float angle = math.degrees(math.atan2(local.z, -local.y) - math.atan2(bind.z, -bind.y));
            return angle < -120f ? angle + 360f : angle > 240f ? angle - 360f : angle;
        }

        /// <summary>Closest pole on the two-bone knee circle satisfying the pelvis sagittal hip limit.
        /// Only the knee plane changes: joint, ankle, segment lengths and contact goals stay fixed.</summary>
        public static float3 LimitHipPole(in UHPALimbData leg, float3 reach, float3 pole,
            quaternion pelvis, float limitDegrees)
        {
            float distance = math.length(reach);
            if (distance < 1e-6f) return pole;
            float3 axis = reach / distance;
            float3 direction = math.normalizesafe(pole - axis * math.dot(pole, axis), pole);
            float along = (leg.UpperLength * leg.UpperLength - leg.LowerLength * leg.LowerLength
                + distance * distance) / (2f * distance);
            float radius = math.sqrt(math.max(0f, leg.UpperLength * leg.UpperLength - along * along));
            float3 thigh = axis * along + direction * radius;
            if (radius < 1e-6f || HipFlexion(leg, thigh, pelvis) <= limitDegrees) return direction;
            float3 bind = leg.MiddleReference - leg.UpperReference;
            float boundary = math.atan2(bind.z, -bind.y) + math.radians(limitDegrees);
            float3 normal = math.rotate(pelvis, new float3(0f, math.sin(boundary), math.cos(boundary)));
            float3 cross = math.normalizesafe(math.cross(axis, direction));
            float a = radius * math.dot(normal, direction), b = radius * math.dot(normal, cross);
            float magnitude = math.sqrt(a * a + b * b);
            float constant = along * math.dot(normal, axis);
            if (magnitude < 1e-6f || math.abs(constant) > magnitude) return direction;
            float phase = math.atan2(b, a), span = math.acos(math.clamp(-constant / magnitude, -1f, 1f));
            float first = math.atan2(math.sin(phase - span), math.cos(phase - span));
            float second = math.atan2(math.sin(phase + span), math.cos(phase + span));
            float angle = math.abs(first) <= math.abs(second) ? first : second;
            return direction * math.cos(angle) + cross * math.sin(angle);
        }

        /// <summary>Distance (metres) from a point to the trunk line: hips bone, spine, chest and head, posed
        /// with the root-frame pelvis rotation and spine lean (as the motion source applies them).</summary>
        public static float TrunkDistance(in UHPABodyData body, float3 hips, quaternion rotation, quaternion pelvis,
            float lean, float3 point)
        {
            quaternion torso = quaternion.RotateX(lean);
            float3 spine = math.rotate(pelvis, body.SpineReference - body.HipsReference);
            quaternion half = math.slerp(quaternion.identity, torso, .5f);
            float3 chest = spine + math.rotate(math.mul(half, pelvis), body.ChestReference - body.SpineReference);
            float3 head = chest + math.rotate(math.mul(torso, pelvis), body.HeadReference - body.ChestReference);
            float3 p = math.rotate(math.inverse(rotation), point - hips);
            return math.min(SegmentDistance(p, float3.zero, spine), math.min(SegmentDistance(p, spine, chest), SegmentDistance(p, chest, head)));
        }

        private static float SegmentDistance(float3 p, float3 a, float3 b)
        {
            float3 ab = b - a;
            float u = math.saturate(math.dot(p - a, ab) / math.max(math.lengthsq(ab), 1e-10f));
            return math.distance(p, a + ab * u);
        }

        /// <summary>True when the leg IK reaching ankle from the posed hip joint keeps the hip flexion within
        /// limit (degrees) and the knee at least clearance (metres) from the trunk line.</summary>
        public static bool LegPostureAllowed(in UHPABodyData body, in UHPALimbData leg, float3 hips, quaternion rotation,
            quaternion pelvis, float lean, float3 ankle, float limit, float clearance)
        {
            float3 joint = hips + math.rotate(rotation, math.rotate(pelvis, leg.UpperReference - body.HipsReference));
            float3 knee = KneePoint(leg, joint, ankle, KneeBend(leg, ankle - joint, math.mul(rotation, pelvis)));
            if (HipFlexion(leg, knee - joint, math.mul(rotation, pelvis)) > limit) return false;
            return TrunkDistance(body, hips, rotation, pelvis, lean, knee) >= clearance;
        }

        /// <summary>A free mantling foot within the leg posture limits. When the leg IK would take the thigh
        /// past the hip flexion limit or the knee into the trunk, the knee is set at the highest thigh angle
        /// within both (pelvis sagittal plane) and the shin points from it towards where the foot was going,
        /// bent at least as much as the IK would have bent it there (no straight-leg kick), at most 150°, so
        /// the IK bends the knee the same way. (Only swinging the ankle about the hip does not help: a folded
        /// knee follows the bend direction, forward and up.)</summary>
        public static float3 ConstrainLeg(in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData leg, float3 hips,
            quaternion rotation, quaternion pelvis, float lean, float3 ankle)
        {
            float limit = s.MantleHipFlexionDegrees, clearance = s.MantleKneeClearanceFraction * leg.UpperLength;
            if (LegPostureAllowed(body, leg, hips, rotation, pelvis, lean, ankle, limit, clearance)) return ankle;
            quaternion frame = math.mul(rotation, pelvis);
            float3 joint = hips + math.rotate(rotation, math.rotate(pelvis, leg.UpperReference - body.HipsReference));
            float3 local = math.rotate(math.inverse(frame), ankle - joint);
            float3 bind = leg.MiddleReference - leg.UpperReference;
            float offset = math.atan2(bind.z, -bind.y);
            float a = leg.UpperLength, b = leg.LowerLength;
            // The thigh keeps the foot's share of the sideways swing.
            float side = math.clamp(local.x * a / (a + b), -.5f * a, .5f * a);
            float along = math.sqrt(math.max(0f, a * a - side * side));
            float3 knee = default;
            float angle = math.radians(limit);
            for (int i = 0; i < 60; i++, angle -= math.radians(2f))
            {
                float theta = angle + offset;
                knee = new float3(side, -along * math.cos(theta), along * math.sin(theta));
                if (TrunkDistance(body, hips, rotation, pelvis, lean, joint + math.rotate(frame, knee)) >= clearance) break;
            }
            float thigh = math.atan2(knee.z, -knee.y);
            float3 toward = local - knee;
            float shin = math.atan2(toward.z, -toward.y);
            float flexion = thigh - shin;
            flexion -= 2f * math.PI * math.round(flexion / (2f * math.PI));
            // The bend the IK would have given the leg reaching the requested ankle.
            float d = math.clamp(math.length(local), math.abs(a - b) + 1e-5f, a + b);
            float bend = math.PI - math.acos(math.clamp((a * a + b * b - d * d) / (2f * a * b), -1f, 1f));
            flexion = math.clamp(math.max(flexion, bend), math.radians(5f), math.radians(150f));
            shin = thigh - flexion;
            float lateral = math.clamp(local.x - knee.x, -.5f * b, .5f * b);
            float planar = math.sqrt(math.max(0f, b * b - lateral * lateral));
            float3 foot = knee + new float3(lateral, -planar * math.cos(shin), planar * math.sin(shin));
            return joint + math.rotate(frame, foot);
        }

        /// <summary>Plan a mantle from an allowed query result. False when the result is not allowed.</summary>
        public static bool TryPlan(in UHPAMantleResult result, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAMantleQueryInput input, out UHPAMantlePlan plan)
        {
            return MantleReference.TryPlan(result, body, s, input, out plan);
        }

        /// <summary>Lowest hips bone height (world) at depth d and normalized time t from which up to hi the
        /// lead leg reaches ankle with a bent knee (at most 0.95 of its reach) within the posture limits less
        /// the planning margin, with the planned trunk pitch. Scans down from the highest height within reach
        /// at or under hi in steps of 0.01 L; above hi when there is none.</summary>
        internal static float LeadHipsHeight(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPALimbData leg, float d, float t, float3 ankle, float lo, float hi)
        {
            float pitch = PitchAt(plan, t);
            SplitPitch(pitch, PelvisShareAt(plan, t), out var pelvis, out float lean);
            float limit = s.MantleHipFlexionDegrees - FlexionMarginDegrees;
            float clearance = s.MantleKneeClearanceFraction * leg.UpperLength;
            float reach = .95f * math.min(body.MinimumLegReach, leg.Reach), step = .01f * body.MinimumLegReach;
            float3 hips = plan.EdgePoint + plan.Into * d + plan.Right * plan.Lateral;
            float best = hi + step;
            for (float y = hi; y >= lo; y -= step)
            {
                hips.y = y;
                float3 joint = hips + math.rotate(plan.Rotation, math.rotate(pelvis, leg.UpperReference - body.HipsReference));
                // From above, the first height within the leg's reach starts the scan.
                bool inReach = math.distance(joint, ankle) <= reach;
                if (!inReach && best > hi) continue;
                if (!inReach || !LegPostureAllowed(body, leg, hips, plan.Rotation, pelvis, lean, ankle, limit, clearance)) break;
                best = y;
            }
            return best;
        }

        /// <summary>Knee-first event times (fractions of T; hypotheses): the knee lands at the lockout, stays
        /// while the hips rise over it, then the foot steps in front of it. The foot's swing starts soon after
        /// the knee lands (it first rises behind the knee, then comes through as the hips are up): with the
        /// knee held until 0.64 the step-through had 0.16 T (0.1 s for the step-up) and snapped
        /// (2026-11-08 leg pop review).</summary>
        private static UHPAMantleTimes KneeFirstTimes => new UHPAMantleTimes
        {
            HandPlant = .18f, LeftRelease = .64f, RightRelease = .68f, LeadOff = .26f, KneeOn = .5f, KneeOff = .54f,
            LeadOn = .8f, TrailOff = .25f, TrailOn = .97f
        };

        // Tangents (per unit t): start and end with the approach and exit speeds; the low point turns with zero
        // vertical speed; the creep after the lockout keeps a little upward speed (no freeze).
        private static void SetTangents(ref UHPAMantlePlan plan, float approach, bool step)
        {
            ref var k0 = ref plan.Hip0; ref var k1 = ref plan.Hip1; ref var k2 = ref plan.Hip2;
            ref var k3 = ref plan.Hip3; ref var k4 = ref plan.Hip4;
            k0.DepthRate = approach * plan.Duration;
            k4.DepthRate = plan.ExitSpeed * plan.Duration;
            k1.DepthRate = Tangent(k0.T, k0.Depth, k1.T, k1.Depth, k2.T, k2.Depth);
            k2.DepthRate = Tangent(k1.T, k1.Depth, k2.T, k2.Depth, k3.T, k3.Depth);
            k3.DepthRate = Tangent(k2.T, k2.Depth, k3.T, k3.Depth, 1f, k4.Depth);
            k0.HeightRate = k1.HeightRate = k4.HeightRate = 0f;
            k2.HeightRate = step || plan.KneeFirst != 0 ? Tangent(k1.T, k1.Height, k2.T, k2.Height, k3.T, k3.Height)
                : .5f * (k3.Height - k2.Height) / (k3.T - k2.T);
            k3.HeightRate = Tangent(k2.T, k2.Height, k3.T, k3.Height, 1f, k4.Height);
        }

        // Ankle minus sole contact for a foot flat on the top.
        private static float3 LandingOffset(in UHPAMantlePlan plan, in UHPAGaitSettings s, in UHPALimbData leg)
        {
            quaternion foot = GaitMath.FootRotation(plan.Rotation, leg, plan.TopNormal, s);
            return math.mul(math.mul(foot, math.inverse(leg.EndRotationInRoot)), leg.EndReference - leg.ContactReference);
        }

        // Smallest contact depth (along Into) at which the whole sole of a foot flat on the top is on it.
        private static float NearLanding(in UHPAMantlePlan plan, in UHPAGaitSettings s, in UHPALimbData leg, float footLength)
        {
            quaternion foot = GaitMath.FootRotation(plan.Rotation, leg, plan.TopNormal, s);
            quaternion sole = math.mul(foot, math.inverse(leg.EndRotationInRoot));
            float3 offset = LandingOffset(plan, s, leg);
            float back = 0f;
            for (int point = 0; point < 4; point++)
                back = math.max(back, -math.dot(offset + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point)), plan.Into));
            return back;
        }

        // Highest hips bone height (world) at depth d where both feet on the top are within 0.95 of their
        // reach (a walking exit stands split), not below floor.
        private static float StandLimit(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPALimbData lead, in UHPALimbData trail, float d, float floor)
        {
            float l = body.MinimumLegReach, y = float.MaxValue;
            float3 hips = plan.EdgePoint + plan.Into * d + plan.Right * plan.Lateral;
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? lead : trail;
                float3 ankle = (side == 0 ? plan.LeadLanding : plan.TrailLanding) + LandingOffset(plan, s, leg);
                float3 joint = hips + math.mul(plan.Rotation, leg.UpperReference - body.HipsReference);
                float horizontal = math.length((joint - ankle).xz);
                float reach = .95f * math.min(l, leg.Reach);
                float highest = ankle.y + math.sqrt(math.max(0f, reach * reach - horizontal * horizontal)) - (leg.UpperReference.y - body.HipsReference.y);
                y = math.min(y, math.max(highest, floor));
            }
            return y;
        }

        // Fritsch–Carlson limited tangent at the middle key: no overshoot between monotone keys.
        private static float Tangent(float ta, float pa, float tb, float pb, float tc, float pc)
        {
            float s0 = (pb - pa) / math.max(tb - ta, 1e-4f), s1 = (pc - pb) / math.max(tc - tb, 1e-4f);
            if (s0 * s1 <= 0f) return 0f;
            float m = ((tc - tb) * s0 + (tb - ta) * s1) / math.max(tc - ta, 1e-4f);
            return math.sign(m) * math.min(math.abs(m), 3f * math.min(math.abs(s0), math.abs(s1)));
        }

        // Hips bone height at which every used palm is at LockoutFraction of the arm's maximum from its
        // shoulder, with the hips at depth d and the trunk at the given pitch.
        private static float LockoutHips(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s, float d, float pitch, float share)
        {
            float best = float.MaxValue;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? plan.LeftPalmUsed : plan.RightPalmUsed) == 0) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 wrist = (left ? plan.LeftPalm : plan.RightPalm) + plan.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float3 hips = plan.EdgePoint + plan.Into * d + plan.Right * plan.Lateral;
                hips.y = 0f;
                float3 shoulder = Shoulder(body, arm, hips, plan.Rotation, quaternion.identity, pitch, share);
                float3 delta = shoulder - wrist;
                float horizontal = math.length(new float3(delta.x, 0, delta.z));
                float target = LockoutFraction * CrawlBodySolver.MaximumArmDistance(arm);
                float vertical = math.sqrt(math.max(0f, target * target - horizontal * horizontal));
                best = math.min(best, wrist.y + vertical - shoulder.y);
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

        private static float Hermite(float p0, float m0, float p1, float m1, float u, float span)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * span * m0
                + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * span * m1;
        }

        private static void Segment(in UHPAMantleKey a, in UHPAMantleKey b, float t, out float depth, out float height)
        {
            float span = math.max(b.T - a.T, 1e-4f);
            float u = math.saturate((t - a.T) / span);
            depth = Hermite(a.Depth, a.DepthRate, b.Depth, b.DepthRate, u, span);
            height = Hermite(a.Height, a.HeightRate, b.Height, b.HeightRate, u, span);
        }

        /// <summary>Planned hips bone (depth from the face, world height) at normalized time t.</summary>
        public static void SamplePelvis(in UHPAMantlePlan plan, float t, out float depth, out float height)
        {
            if (plan.ReferenceDriven != 0)
            {
                float3 hip = MantleReference.Sample(plan, t).Hips;
                depth = math.dot(hip - plan.EdgePoint, plan.Into);
                height = hip.y;
                return;
            }
            t = math.saturate(t);
            if (t < plan.Hip1.T) Segment(plan.Hip0, plan.Hip1, t, out depth, out height);
            else if (t < plan.Hip2.T) Segment(plan.Hip1, plan.Hip2, t, out depth, out height);
            else if (t < plan.Hip3.T) Segment(plan.Hip2, plan.Hip3, t, out depth, out height);
            else Segment(plan.Hip3, plan.Hip4, t, out depth, out height);
        }

        /// <summary>Planned hips bone world position at normalized time t.</summary>
        public static float3 PelvisPoint(in UHPAMantlePlan plan, float t)
        {
            if (plan.ReferenceDriven != 0) return MantleReference.Sample(plan, t).Hips;
            SamplePelvis(plan, t, out float d, out float y);
            float3 p = plan.EdgePoint + plan.Into * d + plan.Right * plan.Lateral;
            p.y = y;
            return p;
        }

        /// <summary>Root path the controller follows (normalized time t). Horizontally the root follows the
        /// pelvis curve; it keeps a capsule radius from the face until it has risen to the top, which it does
        /// by the lockout (the capsule is a host matter: the visible body is the pelvis curve).</summary>
        public static void SampleRoot(in UHPAMantlePlan plan, float t, out float3 position, out quaternion rotation)
        {
            if (plan.ReferenceDriven != 0)
            {
                float3 hip = MantleReference.Sample(plan, t).Hips;
                float referenceRise = S(t / plan.Times.TrailOn);
                float referenceDepth = math.dot(hip - plan.EdgePoint, plan.Into) - plan.HipsForward;
                float referenceWall = math.min(referenceDepth, -plan.CapsuleRadius);
                referenceDepth = math.lerp(referenceWall, referenceDepth, S((referenceRise - .6f) / .4f));
                position = hip + plan.Into * (referenceDepth - math.dot(hip - plan.EdgePoint, plan.Into));
                position.y = math.lerp(plan.StartRoot.y, plan.EdgePoint.y, referenceRise);
                rotation = math.slerp(plan.StartRotation, plan.Rotation, MantleReference.EntryBlend(plan,t));
                return;
            }
            t = math.saturate(t);
            SamplePelvis(plan, t, out float hipDepth, out _);
            float depth = hipDepth - plan.HipsForward;
            float rise = S(t / plan.Hip2.T);
            float y = math.lerp(plan.StartRoot.y, plan.EdgePoint.y, rise);
            float wall = math.min(depth, -plan.CapsuleRadius);
            depth = math.lerp(wall, depth, S((rise - .6f) / .4f));
            // A body already closer to the face than its capsule (EditMode, hosts without capsules).
            depth = math.max(depth, math.min(plan.StartDepth, hipDepth - plan.HipsForward));
            position = plan.EdgePoint + plan.Into * depth + plan.Right * plan.Lateral;
            position.y = y;
            rotation = math.slerp(plan.StartRotation, plan.Rotation, S(t / ReachEnd));
        }

        /// <summary>Style trunk pitch (radians) before the palm reach constraint: up to the peak over the
        /// hands, back to upright by the end (hypotheses).</summary>
        public static float PitchAt(in UHPAMantlePlan plan, float t)
        {
            if (plan.ReferenceDriven != 0) return MantleReference.Sample(plan, t).Pitch;
            float peak = plan.PeakPitch, tp = math.max(plan.PeakPitchTime, .05f);
            if (t < tp) return peak * S(t / tp);
            // Held over the hands while the hips creep forward (straightening earlier lifts the shoulders
            // off the locked arms), then upright by the end.
            if (t < TransferEnd) return peak;
            return peak * (1f - S((t - TransferEnd) / (1f - TransferEnd)));
        }
    }
}

namespace UHPA.Gait
{
    public static partial class GaitCycle
    {
        private struct MantleFrame
        {
            /// <summary>Hips bone (world) and the root facing.</summary>
            public float3 Hip;
            public quaternion Rotation;
            /// <summary>Root-frame pelvis rotation, spine lean and total pitch (radians).</summary>
            public quaternion Pelvis;
            public float Lean, Pitch;
            public float LeftPalmWeight, RightPalmWeight;
            public float3 LeftPalm, RightPalm;
            public byte LeftPlanted, RightPlanted;
        }

        private const float MantleStartHalfLife = .1f;

        /// <summary>Start, finish or abort the mantle. True while the mantle is active: the gait cycle is
        /// frozen (no root-jump reset, no stepping) and the mantle pose replaces it.</summary>
        internal static bool MantleAdvance(ref UHPAMantlePlan held, ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input)
        {
            var command = input.Mantle;
            if (command.Active != 0 && command.Plan.Valid != 0)
            {
                if (state.Mantle.Active == 0) MantleCapture(ref state, body, s, command.Plan);
                state.Mantle.Active = 1;
                held = command.Plan;
                state.Mantle.Time = math.saturate(command.Time);
                state.Mantle.BlendOut = 0f;
                state.Mantle.InertiaPending = 0;
                // The measured walking prefix uses the real locomotion integrator. Freeze only
                // after MantleApply captures its current lower body at the reach crop.
                if(command.Plan.ReferenceDriven!=0 && state.Mantle.LegsCaptured==0) return false;
                state.PreviousRootPosition = input.RootPosition;
                state.PreviousRootRotation = input.RootRotation;
                return true;
            }
            if (state.Mantle.Active != 0)
            {
                state.Mantle.Active = 0;
                state.Mantle.BlendOut = 1f;
                state.Mantle.InertiaPending = 1;
                state.Mantle.InertiaSeconds = 0f;
                MantleReseed(held, ref state, body, s, input, state.Mantle.Time >= 1f - 1e-3f);
            }
            else if (state.Mantle.BlendOut > 0f)
            {
                state.Mantle.InertiaSeconds += input.DeltaTime;
                state.Mantle.BlendOut = math.max(0f, 1f - state.Mantle.InertiaSeconds / MantleCycle.BlendOutSeconds);
            }
            return false;
        }

        internal static bool MantleEngaged(in UHPAGaitState state) => state.Mantle.Active != 0 || state.Mantle.BlendOut > 0f;

        private static float3 Decay(float3 x0, float3 v0, float seconds, float halfLife)
        {
            float y = 2f * math.LN2 / math.max(halfLife, 1e-4f);
            return math.exp(-y * seconds) * (x0 + (v0 + x0 * y) * seconds);
        }

        private static float Decay(float x0, float v0, float seconds, float halfLife)
            => Decay(new float3(x0, 0, 0), new float3(v0, 0, 0), seconds, halfLife).x;

        private static float3 RotationVector(quaternion q)
        {
            q = math.normalizesafe(q);
            if (q.value.w < 0f) q.value = -q.value;
            float sine = math.length(q.value.xyz);
            if (sine < 1e-6f) return float3.zero;
            return q.value.xyz / sine * (2f * math.atan2(sine, q.value.w));
        }

        private static quaternion FromRotationVector(float3 v)
        {
            float angle = math.length(v);
            return angle < 1e-6f ? quaternion.identity : quaternion.AxisAngle(v / angle, angle);
        }

        private static void MantleCapture(ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAMantlePlan plan)
        {
            ref var m = ref state.Mantle;
            m.LegsCaptured=(byte)(plan.ReferenceDriven!=0?0:1);
            m.LegCaptureTime=0f;
            var last = state.LastOutput;
            var previous = state.PreviousInput;
            m.StartLeftAnkle = last.LeftFoot.Position;
            m.StartRightAnkle = last.RightFoot.Position;
            m.StartLeftPlanted = state.LeftFoot.Planted;
            m.StartRightPlanted = state.RightFoot.Planted;
            m.StartLeftRotation = last.LeftFoot.Rotation;
            m.StartRightRotation = last.RightFoot.Rotation;
            m.StartPelvisRotation = last.PelvisRotation;
            m.LegStartPelvisRotation=last.PelvisRotation;
            m.StartHead = last.HeadRotation;
            m.StartLean = last.TorsoLeanRadians;
            m.StartCounterYaw = last.TorsoCounterYawRadians;
            m.StartLeftPalm = CaptureMantlePalm(body, s, body.LeftArm, last.LeftHand, last, previous, plan);
            m.StartRightPalm = CaptureMantlePalm(body, s, body.RightArm, last.RightHand, last, previous, plan);
            m.InertiaPending = 0;
            float3 hip = previous.RootPosition + math.mul(previous.RootRotation, body.HipsReference + last.PelvisOffsetInRoot);
            m.WalkingHip=hip;m.WalkingHipVelocity=state.SmoothedVelocity;
            m.StartHipOffset = hip - MantleCycle.PelvisPoint(plan, 0f);
            float3 velocity = state.SmoothedVelocity;
            velocity.y = 0f;
            m.StartHipVelocity = velocity - plan.Into * (plan.Hip0.DepthRate / math.max(plan.Duration, 1e-3f));
            MantleSetFoot(ref m, body, s, plan, state.LeftFoot, true);
            MantleSetFoot(ref m, body, s, plan, state.RightFoot, false);
        }

        private static float3 CaptureMantlePalm(in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData arm,
            in UHPAHandGaitOutput hand, in UHPAGaitOutput last, in UHPAGaitInput previous, in UHPAMantlePlan plan)
        {
            quaternion torso = math.mul(quaternion.RotateY(last.TorsoCounterYawRadians), quaternion.RotateX(last.TorsoLeanRadians));
            float3 shoulder = MantleCycle.ShoulderInRoot(body, arm, body.HipsReference + last.PelvisOffsetInRoot,
                last.PelvisRotation, torso);
            float3 wrist = shoulder + math.rotate(math.mul(torso, last.PelvisRotation), hand.TargetInRoot - arm.UpperReference);
            return previous.RootPosition + math.rotate(previous.RootRotation, wrist)
                - plan.TopNormal * CrawlContact.PalmDepth(arm, body, s);
        }

        // Where a foot is set for the push. A planted foot near its set spot stays; a foot far from it (or in
        // the air) steps there early in the load-up. The step-up lead foot goes straight to the top instead.
        private static void MantleSetFoot(ref UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAMantlePlan plan, in UHPAFootGaitState foot, bool left)
        {
            if (plan.ReferenceDriven != 0)
            {
                if (left) { m.SetLeftAnkle = m.StartLeftAnkle; m.SetLeftRotation = m.StartLeftRotation; }
                else { m.SetRightAnkle = m.StartRightAnkle; m.SetRightRotation = m.StartRightRotation; }
                return;
            }
            var leg = left ? body.LeftLeg : body.RightLeg;
            bool lead = left == (plan.LeadLeft != 0);
            float l = body.MinimumLegReach;
            float3 start = left ? m.StartLeftAnkle : m.StartRightAnkle;
            quaternion startRotation = left ? m.StartLeftRotation : m.StartRightRotation;
            quaternion rotation = GaitMath.FootRotation(plan.Rotation, leg, new float3(0, 1, 0), s);
            float footLength = s.FootLengthHeightFraction * body.Height;
            float width = GaitMath.HipWidth(body) * s.MinimumHalfWidthFraction;
            float lateral = left ? math.min(leg.ContactReference.x, -width) : math.max(leg.ContactReference.x, width);
            float3 ankleOffset = AnkleOffset(leg, rotation);
            float toe = ToeAhead(plan, leg, rotation, footLength);
            float depth = plan.Hip1.Depth + (lead ? .04f : -.06f) * l;
            depth = math.min(depth, -toe - .04f * l);
            float3 contact = plan.EdgePoint + plan.Into * depth + plan.Right * plan.Lateral
                + math.mul(plan.Rotation, new float3(lateral, 0, 0));
            contact.y = start.y - AnkleOffset(leg, startRotation).y;
            contact.y = math.min(contact.y, plan.StartRoot.y + .02f * l);
            contact.y = math.max(contact.y, plan.StartRoot.y);
            float3 set = contact + ankleOffset;
            float3 startContact = start - AnkleOffset(leg, startRotation);
            float2 gap = (startContact - contact).xz;
            float startToe = math.dot(start + math.mul(math.mul(startRotation, math.inverse(leg.EndRotationInRoot)),
                FootClearance.SoleOffset(leg, footLength, 1)) - plan.EdgePoint, plan.Into);
            bool stays = foot.Planted != 0 && math.length(gap) < .3f * l && startToe < -.02f * l;
            float begin = 0f, end = 0f;
            // The step-up lead foot goes straight to the top: from where it stands, or, caught in the air,
            // continuing from there at once (SetEnd < 0).
            if (lead && plan.Class == UHPAMantleClass.StepUp) { stays = true; if (foot.Planted == 0) end = -1f; }
            if (!stays)
            {
                if (foot.Planted == 0)
                {
                    float remaining = (1f - math.saturate(foot.SwingProgress)) * foot.SwingSeconds / math.max(plan.Duration, 1e-3f);
                    end = math.clamp(remaining, .08f, .16f);
                }
                else if (lead) { begin = .06f; end = math.min(.18f, plan.Times.LeadOff - .04f); }
                else end = .12f;
            }
            if (left)
            {
                m.SetLeftAnkle = stays ? start : set; m.SetLeftRotation = stays ? startRotation : rotation;
                m.SetLeftStart = begin; m.SetLeftEnd = end;
            }
            else
            {
                m.SetRightAnkle = stays ? start : set; m.SetRightRotation = stays ? startRotation : rotation;
                m.SetRightStart = begin; m.SetRightEnd = end;
            }
        }

        // Toes ahead of the ankle along Into for a foot rotation (largest sole point).
        private static float ToeAhead(in UHPAMantlePlan plan, in UHPALimbData leg, quaternion rotation, float footLength)
        {
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float ahead = 0f;
            for (int point = 0; point < 4; point++)
                ahead = math.max(ahead, math.dot(math.mul(sole, FootClearance.SoleOffset(leg, footLength, point)), plan.Into));
            return ahead;
        }

        // Gait state under the mantle's end pose: feet planted where the mantle put them (finish) or under the
        // root on the host's ground (abort), the pelvis where the mantle left it, the controller velocity
        // kept, so a walking exit starts the cycle at once (spec §11 start: the trailing foot steps first).
        // Not a reset (ResetCount unchanged).
        private static void MantleReseed(in UHPAMantlePlan held, ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, bool finished)
        {
            ref readonly var plan = ref held;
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
            float3 velocity = input.ActualVelocity;
            velocity.y = 0f;
            float length = math.max(body.MinimumLegReach, 1e-4f);
            state.SmoothedVelocity = state.PreviousSmoothedVelocity = velocity;
            state.Froude = math.lengthsq(velocity) / (s.Gravity * length);
            state.Mode = math.length(velocity) < s.IdleSpeedFraction * math.sqrt(s.Gravity * length) ? UHPAGaitMode.Idle : UHPAGaitMode.Walk;
            state.PelvisVelocity = float3.zero;
            state.PelvisRotation = quaternion.identity;
            state.TorsoLeanRadians = state.LastOutput.TorsoLeanRadians;
            state.TorsoCounterYawRadians = state.HeadPitchRadians = 0f;
            state.StairTread = 0f;
            state.StairEdgeValid = state.StairLastRiserValid = 0;
            // The hips stay where the mantle left them in the world (the root moved on this frame).
            var previous = state.Previous;
            float3 hip = previous.RootPosition + math.mul(previous.RootRotation, body.HipsReference + state.LastOutput.PelvisOffsetInRoot);
            state.PelvisOffsetInRoot = finished
                ? math.mul(math.inverse(input.RootRotation), hip - input.RootPosition) - body.HipsReference
                : new float3(0, SupportHeight(body, state, input) - s.PelvisRestLowerFraction * length, 0);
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

        private static void CaptureWalkingLegs(in UHPAMantlePlan held, ref UHPAMantleState m,in UHPABodyData body,
            in UHPAGaitInput input,in UHPAGaitOutput walking)
        {
            m.LegsCaptured=1;m.LegCaptureTime=m.Time;
            m.StartLeftAnkle=walking.LeftFoot.Position;m.StartRightAnkle=walking.RightFoot.Position;
            m.StartLeftRotation=walking.LeftFoot.Rotation;m.StartRightRotation=walking.RightFoot.Rotation;
            m.StartLeftPlanted=walking.LeftFoot.Planted;m.StartRightPlanted=walking.RightFoot.Planted;
            m.LegStartPelvisRotation=walking.PelvisRotation;
            float3 hip=input.RootPosition+math.rotate(input.RootRotation,body.HipsReference+walking.PelvisOffsetInRoot);
            m.LegStartHipOffset=hip-MantleReference.Sample(held,m.Time).Hips;
            m.LegStartHipVelocity=m.WalkingHipVelocity-MantleReference.HipVelocity(held,m.Time);
        }

        // Capture matching hypothesis: retain the existing critically damped onset, then remove
        // only its endpoint tail so the measured bilateral hand-support pose matches the baked body
        // exactly (position and velocity). No capture offset survives into floor-contact release.
        private static float3 LegCaptureOffset(in UHPAMantleState m, in UHPAMantlePlan plan,float time)
        {
            float duration=(plan.Times.HandPlant-m.LegCaptureTime)*plan.Duration;
            float seconds=math.max(0f,time-m.LegCaptureTime)*plan.Duration;
            if(duration<=0f||seconds>=duration) return float3.zero;
            float y=2f*math.LN2/MantleStartHalfLife;
            float3 end=Decay(m.LegStartHipOffset,m.LegStartHipVelocity,duration,MantleStartHalfLife);
            float3 endRate=math.exp(-y*duration)*(m.LegStartHipVelocity
                -y*(m.LegStartHipVelocity+m.LegStartHipOffset*y)*duration);
            float u=seconds/duration,u2=u*u,u3=u2*u;
            float3 tail=(-2f*u3+3f*u2)*end+(u3-u2)*duration*endRate;
            return Decay(m.LegStartHipOffset,m.LegStartHipVelocity,seconds,MantleStartHalfLife)-tail;
        }

        private static float LegCaptureBlend(in UHPAMantleState m, in UHPAMantlePlan plan,float time)
        {
            if(m.LegsCaptured==0||time<=m.LegCaptureTime) return 0f;
            float start=MantleReference.EntryBlend(plan,m.LegCaptureTime);
            return MantleCycle.S((MantleReference.EntryBlend(plan,time)-start)/math.max(1f-start,1e-6f));
        }

        internal static void MantleApply(in UHPAMantlePlan held, ref UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            output.Mantle = default;
            ref var m = ref state.Mantle;
            if (m.Active == 0)
            {
                if (m.BlendOut > 0f) MantleInertia(held, ref m, body, s, input, ref output);
                return;
            }
            ref readonly var plan = ref held;
            float t = m.Time;
            bool walkingPrelude=plan.ReferenceDriven!=0 && m.LegsCaptured==0;
            if(walkingPrelude)
            {
                float3 hip=input.RootPosition+math.rotate(input.RootRotation,body.HipsReference+output.PelvisOffsetInRoot);
                m.WalkingHipVelocity=(hip-m.WalkingHip)/math.max(input.DeltaTime,1e-6f);
                m.WalkingHip=hip;
                if(t>=plan.FootCaptureTime) CaptureWalkingLegs(held, ref m,body,input,output);
            }
            var frame = MantleFrameAt(held, m, body, s, t);
            MantleFeet(held, m, body, s, t, frame, out var left, out var right);
            if(walkingPrelude)
            {
                left=output.LeftFoot;right=output.RightFoot;
                frame.Hip=input.RootPosition+math.rotate(input.RootRotation,body.HipsReference+output.PelvisOffsetInRoot);
                frame.Pelvis=output.PelvisRotation;
            }
            float w = MantleCycle.S(t / MantleCycle.ReachEnd);
            output.LeftFoot = left;
            output.RightFoot = right;
            output.PelvisOffsetInRoot = math.mul(math.inverse(input.RootRotation), frame.Hip - input.RootPosition) - body.HipsReference;
            output.PelvisRotation = frame.Pelvis;
            output.TorsoLeanRadians = frame.Lean + m.StartLean * (1f - w);
            output.TorsoCounterYawRadians = m.StartCounterYaw * (1f - w);
            output.HeadRotation = math.slerp(m.StartHead, quaternion.RotateX(MantleGaze(held, m, body, frame, t)), MantleCycle.S(t / .15f));
            // Arm clearance (root-frame torso silhouette) does not hold with the trunk pitched over the hands.
            output.LeftHand.HasArmClearance = output.RightHand.HasArmClearance = 0;
            output.Mantle = new UHPAMantleOutput
            {
                Blend = 1f,
                Phase = MantleCycle.PhaseAt(t),
                Time = t,
                LeftPalm = frame.LeftPalm,
                RightPalm = frame.RightPalm,
                PalmNormal = plan.TopNormal,
                LeftPalmWeight = frame.LeftPalmWeight,
                RightPalmWeight = frame.RightPalmWeight,
                LeftPalmPlanted = frame.LeftPlanted,
                RightPalmPlanted = frame.RightPlanted,
                Pitch = frame.Pitch,
                KneeHingeWeight = plan.ReferenceDriven!=0?LegCaptureBlend(m, held,t):1f,
                ReferenceLegBendWeight = plan.ReferenceDriven*LegCaptureBlend(m, held,t),
                ReferenceBendWeight = plan.ReferenceDriven * MantleReference.EntryBlend(plan,t),
                LeftKneeHint = plan.ReferenceDriven != 0 ? MantleReference.KneeBend(plan, t, body.LeftLeg, true,
                    left.Position - frame.Hip - math.rotate(math.mul(frame.Rotation, frame.Pelvis), body.LeftLeg.UpperReference - body.HipsReference)) : float3.zero,
                RightKneeHint = plan.ReferenceDriven != 0 ? MantleReference.KneeBend(plan, t, body.RightLeg, false,
                    right.Position - frame.Hip - math.rotate(math.mul(frame.Rotation, frame.Pelvis), body.RightLeg.UpperReference - body.HipsReference)) : float3.zero
            };
            // The exit pose and its rates, for the inertialization that hands the pose back to the gait.
            float dt = math.max(input.DeltaTime, 1e-4f);
            m.ExitLeftFootRate = (left.Position - m.ExitLeftFoot) / dt;
            m.ExitRightFootRate = (right.Position - m.ExitRightFoot) / dt;
            m.ExitPelvisRate = (output.PelvisOffsetInRoot - m.ExitPelvis) / dt;
            m.ExitLeanRate = (output.TorsoLeanRadians - m.ExitLean) / dt;
            m.ExitLeftFoot = left.Position;
            m.ExitRightFoot = right.Position;
            m.ExitLeftHandTarget = output.LeftHand.TargetInRoot;
            m.ExitRightHandTarget = output.RightHand.TargetInRoot;
            m.ExitLeftElbowTarget = output.LeftHand.ElbowInRoot;
            m.ExitRightElbowTarget = output.RightHand.ElbowInRoot;
            m.ExitPelvis = output.PelvisOffsetInRoot;
            m.ExitLean = output.TorsoLeanRadians;
            m.ExitPelvisRotation = output.PelvisRotation;
            m.ExitHead = output.HeadRotation;
            m.ExitLeftFootRotation = left.Rotation;
            m.ExitRightFootRotation = right.Rotation;
            if (t <= 1e-4f) m.ExitLeftFootRate = m.ExitRightFootRate = m.ExitPelvisRate = float3.zero;
        }

        // After the mantle: the gait pose plus the mantle-minus-gait offsets measured on the first gait frame,
        // decaying as a critically damped spring (inertialization, Bollo GDC 2018). Palms of an aborted
        // mantle let go over the same window.
        private static void MantleInertia(in UHPAMantlePlan held, ref UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAGaitInput input, ref UHPAGaitOutput output)
        {
            float dt = input.DeltaTime;
            if (m.InertiaPending != 0)
            {
                m.InertiaPending = 0;
                m.InertiaLeftFoot = m.ExitLeftFoot + m.ExitLeftFootRate * dt - output.LeftFoot.Position;
                m.InertiaRightFoot = m.ExitRightFoot + m.ExitRightFootRate * dt - output.RightFoot.Position;
                m.InertiaPelvis = m.ExitPelvis + m.ExitPelvisRate * dt - output.PelvisOffsetInRoot;
                m.InertiaPelvisRotation = RotationVector(math.mul(m.ExitPelvisRotation, math.inverse(output.PelvisRotation)));
                m.InertiaHead = RotationVector(math.mul(m.ExitHead, math.inverse(output.HeadRotation)));
                m.InertiaLeftFootRotation = RotationVector(math.mul(m.ExitLeftFootRotation, math.inverse(output.LeftFoot.Rotation)));
                m.InertiaRightFootRotation = RotationVector(math.mul(m.ExitRightFootRotation, math.inverse(output.RightFoot.Rotation)));
                m.InertiaLean = m.ExitLean + m.ExitLeanRate * dt - output.TorsoLeanRadians;
                m.InertiaLeftHandTarget = m.ExitLeftHandTarget - output.LeftHand.TargetInRoot;
                m.InertiaRightHandTarget = m.ExitRightHandTarget - output.RightHand.TargetInRoot;
                m.InertiaLeftElbowTarget = m.ExitLeftElbowTarget - output.LeftHand.ElbowInRoot;
                m.InertiaRightElbowTarget = m.ExitRightElbowTarget - output.RightHand.ElbowInRoot;
                m.InertiaSeconds = 0f;
            }
            float time = m.InertiaSeconds, life = MantleCycle.InertiaHalfLife;
            float3 leftFoot = Decay(m.InertiaLeftFoot, float3.zero, time, life);
            float3 rightFoot = Decay(m.InertiaRightFoot, float3.zero, time, life);
            float rotation = Decay(1f, 0f, time, life);
            // Feet turn about the ankle; the contact point follows the turned sole.
            InertiaFoot(ref output.LeftFoot, leftFoot, FromRotationVector(m.InertiaLeftFootRotation * rotation));
            InertiaFoot(ref output.RightFoot, rightFoot, FromRotationVector(m.InertiaRightFootRotation * rotation));
            // The decaying ankle turn can dip a sole corner 2-3 mm into the top the foot is standing on
            // (MantleShowcaseTests sole-inside); lift a foot over the ledge back onto its surface.
            float footLength = s.FootLengthHeightFraction * body.Height;
            LiftFootOntoLedge(ref output.LeftFoot, body.LeftLeg, held, footLength);
            LiftFootOntoLedge(ref output.RightFoot, body.RightLeg, held, footLength);
            output.PelvisOffsetInRoot += Decay(m.InertiaPelvis, float3.zero, time, life);
            output.PelvisRotation = math.mul(FromRotationVector(m.InertiaPelvisRotation * rotation), output.PelvisRotation);
            output.HeadRotation = math.mul(FromRotationVector(m.InertiaHead * rotation), output.HeadRotation);
            output.TorsoLeanRadians += Decay(m.InertiaLean, 0f, time, life);
            output.LeftHand.TargetInRoot += Decay(m.InertiaLeftHandTarget, float3.zero, time, life);
            output.RightHand.TargetInRoot += Decay(m.InertiaRightHandTarget, float3.zero, time, life);
            output.LeftHand.ElbowInRoot += Decay(m.InertiaLeftElbowTarget, float3.zero, time, life);
            output.RightHand.ElbowInRoot += Decay(m.InertiaRightElbowTarget, float3.zero, time, life);
            output.LeftHand.HasArmClearance = output.RightHand.HasArmClearance = 0;
            if (m.Time < 1f)
            {
                var frame = MantleFrameAt(held, m, body, s, m.Time);
                float fade = MantleCycle.S(m.BlendOut);
                output.Mantle = new UHPAMantleOutput
                {
                    Blend = fade, Phase = MantleCycle.PhaseAt(m.Time), Time = m.Time,
                    LeftPalm = frame.LeftPalm, RightPalm = frame.RightPalm, PalmNormal = held.TopNormal,
                    LeftPalmWeight = frame.LeftPalmWeight * fade, RightPalmWeight = frame.RightPalmWeight * fade,
                    KneeHingeWeight = fade
                };
            }
            else output.Mantle = new UHPAMantleOutput { Blend = m.BlendOut, Phase = UHPAMantlePhase.None, Time = 1f,
                KneeHingeWeight = MantleCycle.S(m.BlendOut) };
            if (held.ReferenceDriven != 0)
            {
                float3 hip = input.RootPosition + math.rotate(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
                quaternion pelvis = math.mul(input.RootRotation, output.PelvisRotation);
                output.Mantle.ReferenceBendWeight = MantleCycle.S(m.BlendOut);
                output.Mantle.ReferenceLegBendWeight = MantleCycle.S(m.BlendOut);
                output.Mantle.LeftKneeHint = MantleReference.KneeBend(held, m.Time, body.LeftLeg, true,
                    output.LeftFoot.Position - hip - math.rotate(pelvis, body.LeftLeg.UpperReference - body.HipsReference));
                output.Mantle.RightKneeHint = MantleReference.KneeBend(held, m.Time, body.RightLeg, false,
                    output.RightFoot.Position - hip - math.rotate(pelvis, body.RightLeg.UpperReference - body.HipsReference));
            }
        }

        private static void LiftFootOntoLedge(ref UHPAFootGaitOutput foot, in UHPALimbData leg, in UHPAMantlePlan plan, float footLength)
        {
            quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
            float lowest = 0f;
            for (int point = 0; point < 4; point++)
            {
                float3 world = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point));
                if (math.dot(world - plan.EdgePoint, plan.Into) < 0f) return;
                lowest = math.min(lowest, math.dot(world - plan.EdgePoint, plan.TopNormal));
            }
            if (lowest >= 0f || lowest < -.05f * plan.ReferenceLegLength) return;
            float3 lift = plan.TopNormal * -lowest;
            foot.Position += lift;
            foot.ContactPosition += lift;
        }

        private static void InertiaFoot(ref UHPAFootGaitOutput foot, float3 offset, quaternion turn)
        {
            float3 contact = foot.ContactPosition - foot.Position;
            foot.Position += offset;
            foot.Rotation = math.mul(turn, foot.Rotation);
            foot.ContactPosition = foot.Position + math.mul(turn, contact);
        }

        // Head pitch offset (radians, + = down) on top of the trunk: the gaze leads the hands to the edge,
        // then moves ahead along the exit (hypothesis: 1.5 L past the stand point at standing eye height).
        private static float MantleGaze(in UHPAMantlePlan held, in UHPAMantleState m, in UHPABodyData body, in MantleFrame frame, float t)
        {
            ref readonly var plan = ref held;
            float3 head = frame.Hip + math.mul(frame.Rotation, TorsoPoint(body, body.HeadReference, frame.Pelvis, frame.Lean));
            float3 edge = .5f * (plan.LeftPalm + plan.RightPalm);
            float3 ahead = plan.EdgePoint + plan.Into * (plan.StandDepth + 1.5f * body.MinimumLegReach) + plan.Right * plan.Lateral;
            ahead.y = plan.HipStandHeight + .5f * (body.HeadReference.y - body.HipsReference.y);
            float3 target = math.lerp(edge, ahead, MantleCycle.S((t - .35f) / .4f));
            float3 d = target - head;
            float down = math.atan2(-d.y, math.max(math.length(new float3(d.x, 0, d.z)), 1e-3f));
            return math.clamp(down - frame.Pitch, -.95f, .5f);
        }

        // A point on the torso (bind root frame, above the chest) relative to the hips bone, posed.
        private static float3 TorsoPoint(in UHPABodyData body, float3 point, quaternion pelvis, float lean)
        {
            quaternion torso = quaternion.RotateX(lean);
            float3 spine = math.rotate(pelvis, body.SpineReference - body.HipsReference);
            quaternion half = math.slerp(quaternion.identity, torso, .5f);
            float3 chest = spine + math.rotate(math.mul(half, pelvis), body.ChestReference - body.SpineReference);
            return chest + math.rotate(math.mul(torso, pelvis), point - body.ChestReference);
        }

        private static float3 Wrist(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s, in UHPALimbData arm, float3 palm)
            => palm + plan.TopNormal * CrawlContact.PalmDepth(arm, body, s);

        // Palm path: an arc up, over and down onto the spot (u: reach 0..1), then a push-off back and up
        // while it lets go (r: release 0..1).
        private static float3 PalmPath(in UHPAMantlePlan plan, in UHPABodyData body, float3 palm, float u, float r)
        {
            float l = body.MinimumLegReach;
            float3 up = plan.TopNormal, back = -plan.Into;
            if (r > 0f) return palm + up * (.06f * l * math.sin(.5f * math.PI * math.saturate(r))) + back * (.05f * l * math.saturate(r));
            if (u >= 1f) return palm;
            float e = u * u * (3f - 2f * u);
            float3 p0 = palm + back * (.3f * l) - up * (.2f * l), p1 = palm + back * (.32f * l) + up * (.18f * l);
            float3 p2 = palm + back * (.08f * l) + up * (.12f * l);
            float k = 1f - e;
            return k * k * k * p0 + 3f * k * k * e * p1 + 3f * k * e * e * p2 + e * e * e * palm;
        }

        // Hips, trunk pitch and palms at normalized time t (world; root facing from the plan).
        private static MantleFrame MantleFrameAt(in UHPAMantlePlan held, in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s, float t)
        {
            ref readonly var plan = ref held;
            if (plan.ReferenceDriven != 0) return ReferenceMantleFrame(m, held, body, s, t);
            MantleCycle.SampleRoot(plan, t, out _, out quaternion rotation);
            float3 hip = MantleCycle.PelvisPoint(plan, t) + Decay(m.StartHipOffset, m.StartHipVelocity, t * plan.Duration, MantleStartHalfLife);
            quaternion pelvisBase = math.slerp(m.StartPelvisRotation, quaternion.identity, MantleCycle.S(t / .15f));
            float style = MantleCycle.PitchAt(plan, t);
            float share = MantleCycle.PelvisShareAt(plan, t);
            float maximumPitch = math.radians(MantleCycle.MaximumPitchDegrees);
            var frame = new MantleFrame { Hip = hip, Rotation = rotation };
            float pitch = style;
            var times = plan.Times;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? plan.LeftPalmUsed : plan.RightPalmUsed) == 0) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 palm = left ? plan.LeftPalm : plan.RightPalm;
                float u = math.saturate(t / math.max(times.HandPlant, 1e-3f));
                float r = math.saturate((t - (left ? times.LeftRelease : times.RightRelease)) / MantleCycle.ReleaseSpan);
                float3 wrist = Wrist(plan, body, s, arm, palm);
                float maximum = CrawlBodySolver.MaximumArmDistance(arm);
                float required = RequiredPitch(body, arm, hip, rotation, pelvisBase, share, wrist, style, maximumPitch,
                    .985f * maximum, out float distance);
                // Out of reach even at the pitch cap: the palm lets go smoothly instead of overstretching.
                float feasible = 1f - MantleCycle.S((distance - maximum) / (.07f * maximum));
                float weight = MantleCycle.S(u / .5f) * (1f - MantleCycle.S(r)) * feasible;
                // The trunk leans to the spot as the hand travels there (no pitch step at the plant).
                float support = MantleCycle.S(u) * (1f - MantleCycle.S(r)) * feasible;
                pitch = math.max(pitch, math.lerp(style, required, support));
                byte planted = (byte)(u >= 1f && r <= 0f && feasible >= .999f ? 1 : 0);
                float3 point = PalmPath(plan, body, palm, u, r);
                if (left) { frame.LeftPalmWeight = weight; frame.LeftPlanted = planted; frame.LeftPalm = point; }
                else { frame.RightPalmWeight = weight; frame.RightPlanted = planted; frame.RightPalm = point; }
            }
            pitch = math.min(pitch, maximumPitch);
            MantleCycle.SplitPitch(pitch, share, out var pelvis, out float lean);
            frame.Pitch = pitch;
            frame.Lean = lean;
            frame.Pelvis = math.mul(pelvis, pelvisBase);
            return frame;
        }

        private static MantleFrame ReferenceMantleFrame(in UHPAMantleState m, in UHPAMantlePlan plan, in UHPABodyData body,
            in UHPAGaitSettings s, float t)
        {
            ref readonly var p = ref plan;
            var pose = MantleReference.Sample(p, t);
            MantleCycle.SampleRoot(p, t, out _, out quaternion rotation);
            var frame = new MantleFrame
            {
                Hip = pose.Hips + LegCaptureOffset(m, plan,t),
                Rotation = rotation, Pitch = pose.Pitch,
                Pelvis = math.slerp(m.LegStartPelvisRotation, MantleReference.PelvisRotation(p, t), LegCaptureBlend(m, plan,t)),
                Lean = pose.Pitch - pose.PelvisPitch
            };
            var leftSupport = ReferenceMantleFootRaw(m, plan, body, s, t, true);
            var rightSupport = ReferenceMantleFootRaw(m, plan, body, s, t, false);
            frame.Hip.y = MantleReference.FitContactHeight(p, t, body, s, frame.Hip, frame.Pelvis, leftSupport, rightSupport);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0) continue;
                float release = left ? p.Times.LeftRelease : p.Times.RightRelease;
                float u = MantleReference.EntryBlend(p,t);
                float r = math.saturate((t - release) / MantleCycle.ReleaseSpan);
                // Contact release and pose driving are separate: the source hand travels above the
                // box after it lets go. An immediate walking-arm blend would cut through the box.
                float weight = 1f - MantleCycle.S((t - MantleReference.RecenterOff(p))
                    / (1f - MantleReference.RecenterOff(p)));
                byte planted = (byte)(t >= p.Times.HandPlant && t <= release ? 1 : 0);
                float3 point = MantleReference.Palm(p, t, left);
                if (t < p.Times.HandPlant)
                {
                    float3 recordedStart = MantleReference.Palm(p, 0f, left);
                    float3 offset = (left ? m.StartLeftPalm : m.StartRightPalm) - recordedStart;
                    float3 vertical = p.TopNormal * math.dot(offset, p.TopNormal);
                    // Fade the captured vertical displacement by the measured reach apex (I7 f570,
                    // I15 f780), while horizontal displacement follows the full recorded hand reach.
                    point += (offset - vertical) * (1f - u)
                        + vertical * (1f - MantleCycle.S(t / MantleReference.HandReachApex(p)));
                    // The palm arrives from above and behind the edge: the fingers lead the wrist and the
                    // recorded hand pitch otherwise dips them through the top while the wrist is still in
                    // front of the face. Keep a clearance hump over the last stretch, zero at the plant.
                    float3 plantPalm = left ? p.LeftPalm : p.RightPalm;
                    float behind = -math.dot(point - plantPalm, p.Into);
                    float hump = MantleReference.ApproachPalmClearance * p.ReferenceLegLength
                        * MantleCycle.S(math.saturate(behind / (MantleReference.ApproachPalmRamp * p.ReferenceLegLength)))
                        * (1f - MantleCycle.S(math.saturate((behind - .25f * p.ReferenceLegLength) / (.2f * p.ReferenceLegLength))));
                    float height = math.dot(point - plantPalm, p.TopNormal);
                    if (height < hump) point += p.TopNormal * (hump - height);
                }
                if (left) { frame.LeftPalm = point; frame.LeftPalmWeight = weight; frame.LeftPlanted = planted; }
                else { frame.RightPalm = point; frame.RightPalmWeight = weight; frame.RightPlanted = planted; }
            }
            return frame;
        }

        // Main-key planning uses exactly the same post-hand-contact goal and support-height path
        // as the live gait. No walking capture is involved after both floor releases.
        internal static void ReferenceLegGoalForPlan(in UHPAMantlePlan plan,in UHPABodyData body,
            in UHPAGaitSettings settings,float time,bool left,out float3 hips,out quaternion pelvis,out float3 ankle)
        {
            var state=new UHPAMantleState{Time=time,LegsCaptured=1,
                StartLeftRotation=quaternion.identity,StartRightRotation=quaternion.identity,
                LegStartPelvisRotation=quaternion.identity};
            var frame=ReferenceMantleFrame(state, plan,body,settings,time);
            var foot=ReferenceMantleFoot(state, plan,body,settings,time,frame,left);
            hips=frame.Hip;pelvis=math.mul(frame.Rotation,frame.Pelvis);ankle=foot.Position;
        }

        private static UHPAFootGaitOutput ReferenceMantleFoot(in UHPAMantleState m, in UHPAMantlePlan plan, in UHPABodyData body,
            in UHPAGaitSettings s, float t, in MantleFrame frame, bool left)
        {
            var foot = ReferenceMantleFootRaw(m, plan, body, s, t, left);
            float off = left ? plan.Times.TrailOff : plan.Times.LeadOff;
            float on = left ? plan.Times.TrailOn : plan.Times.LeadOn;
            if (t > off && t < on)
            {
                float u = math.saturate((t - off) / (on - off));
                float3 correction = frame.Hip - MantleReference.Sample(plan, t).Hips;
                float3 offset = correction * MantleReference.FreeFootBodyOffsetBlend(plan,t,left)
                    * (1f - MantleReference.FreeFootContactBlend(plan, t, left));
                foot.Position += offset;
                foot.ContactPosition += offset;
            }
            float3 joint = frame.Hip + math.rotate(math.mul(frame.Rotation, frame.Pelvis),
                (left ? body.LeftLeg : body.RightLeg).UpperReference - body.HipsReference);
            if (foot.Planted == 0 && t < on)
            {
                var leg = left ? body.LeftLeg : body.RightLeg;
                // Preparation and flight share the same physical annulus/floor projection. Switching
                // from a height-only correction to a different XY warp at Off creates a handoff seam.
                float3 reachable = MantleReference.ReferenceFreeAnkle(plan,t,leg,left,joint,foot.Position,
                    foot.Rotation,s.FootLengthHeightFraction*body.Height);
                foot.ContactPosition += reachable - foot.Position;
                foot.Position = reachable;
            }
            return foot;
        }

        private static UHPAFootGaitOutput ReferenceMantleFootRaw(in UHPAMantleState m, in UHPAMantlePlan plan, in UHPABodyData body,
            in UHPAGaitSettings s, float t, bool left)
        {
            ref readonly var p = ref plan;
            var pose = MantleReference.Sample(p, t);
            var startPose = MantleReference.Sample(p, 0f);
            var leg = left ? body.LeftLeg : body.RightLeg;
            float off = left ? p.Times.TrailOff : p.Times.LeadOff;
            float on = left ? p.Times.TrailOn : p.Times.LeadOn;
            float3 startAnkle = left ? m.StartLeftAnkle : m.StartRightAnkle;
            quaternion startRotation = left ? m.StartLeftRotation : m.StartRightRotation;
            float footLength=s.FootLengthHeightFraction*body.Height;
            quaternion referenceRotation=MantleReference.ReferenceFootRotation(p,t,leg,s,left,footLength);
            float3 actualStart = startAnkle - AnkleOffset(leg, startRotation);
            float3 first = left ? startPose.LeftSole : startPose.RightSole;
            float3 floorStart=MantleReference.FloorReferenceAnkle(p,t,leg,s,left,footLength)
                -AnkleOffset(leg,referenceRotation);
            float u = math.saturate((t - off) / (on - off));
            float3 sole;
            quaternion rotation;
            byte planted;
            if (t <= off)
            {
                // Finish the incoming walking step first, then prepare the other foot. Each half of
                // the incoming reach is a preparation step (timing adaptation hypothesis), so the body
                // never prepares both feet in the air together.
                bool leftFirst = m.StartLeftPlanted == 0 && m.StartRightPlanted != 0;
                if (m.StartLeftPlanted == m.StartRightPlanted)
                    leftFirst = m.StartLeftAnkle.y - AnkleOffset(body.LeftLeg, m.StartLeftRotation).y
                        >= m.StartRightAnkle.y - AnkleOffset(body.RightLeg, m.StartRightRotation).y;
                bool incomingFirst = left == leftFirst;
                float firstOff=math.min(p.Times.HandPlant,math.min(p.Times.LeadOff,p.Times.TrailOff));
                float split = math.lerp(m.LegCaptureTime,firstOff,.5f);
                float begin = incomingFirst ? m.LegCaptureTime : split;
                float end = incomingFirst ? split : off;
                float uPreparation = math.saturate((t - begin) / (end - begin));
                float settle = MantleCycle.S(uPreparation);
                sole = math.lerp(actualStart, floorStart, settle);
                float preparationLift = .106573371f * p.ReferenceLegLength; // I7 f540 mirrored left sole height/L.
                sole += p.TopNormal * (preparationLift * math.sin(math.PI * uPreparation));
                rotation = math.slerp(startRotation, referenceRotation, settle);
                planted = t <= begin ? (left ? m.StartLeftPlanted : m.StartRightPlanted)
                    : (byte)(t >= end && t < off ? 1 : 0);
            }
            else
            {
                sole = left ? pose.LeftSole : pose.RightSole;
                rotation = referenceRotation;
                planted = (byte)(t >= on ? 1 : 0);
            }
            if (!left && t > MantleReference.RecenterOff(p) && t < MantleReference.RecenterOn(p)) planted = 0;
            float3 ankle = sole + AnkleOffset(leg, rotation);
            return new UHPAFootGaitOutput
            {
                Position = ankle, ContactPosition = ankle - AnkleOffset(leg, rotation),
                Rotation = rotation, Planted = planted, Weight = 1f
            };
        }

        // Smallest trunk pitch at or above the style pitch that brings the shoulder within target of the wrist
        // (pitching forward lowers the shoulder towards a palm ahead of and below it). Bisection.
        private static float RequiredPitch(in UHPABodyData body, in UHPALimbData arm, float3 hip, quaternion rotation,
            quaternion pelvisBase, float share, float3 wrist, float style, float maximum, float target, out float distance)
        {
            float lo = style, hi = math.max(style, maximum);
            distance = math.distance(MantleCycle.Shoulder(body, arm, hip, rotation, pelvisBase, lo, share), wrist);
            if (distance <= target) return lo;
            float far = math.distance(MantleCycle.Shoulder(body, arm, hip, rotation, pelvisBase, hi, share), wrist);
            if (far > target)
            {
                if (far < distance) { distance = far; return hi; }
                return lo;
            }
            for (int i = 0; i < 14; i++)
            {
                float mid = .5f * (lo + hi);
                if (math.distance(MantleCycle.Shoulder(body, arm, hip, rotation, pelvisBase, mid, share), wrist) > target) lo = mid; else hi = mid;
            }
            distance = target;
            return hi;
        }

        /// <summary>Plan check of the foot-first lead swing (MantleCycle.TryPlan): from the set foot (as
        /// MantleSetFoot places it, rolled onto the toes) leaving at off to landingAnkle at on, sampled along the
        /// runtime swing with the runtime constraints at the planned pelvis and trunk pitch; true when the leg
        /// stays within the hip flexion limit and knee clearance (2° tolerance).</summary>
        internal static bool MantleSwingFits(in UHPAMantlePlan plan, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPALimbData leg, float3 landingAnkle, float off, float on)
        {
            float l = body.MinimumLegReach;
            float footLength = s.FootLengthHeightFraction * body.Height;
            quaternion rotation = GaitMath.FootRotation(plan.Rotation, leg, new float3(0, 1, 0), s);
            quaternion onTop = GaitMath.FootRotation(plan.Rotation, leg, plan.TopNormal, s);
            float width = GaitMath.HipWidth(body) * s.MinimumHalfWidthFraction;
            bool left = plan.LeadLeft != 0;
            float lateral = left ? math.min(leg.ContactReference.x, -width) : math.max(leg.ContactReference.x, width);
            float depth = math.min(plan.Hip1.Depth + .04f * l, -ToeAhead(plan, leg, rotation, footLength) - .04f * l);
            float3 contact = plan.EdgePoint + plan.Into * depth + plan.Right * plan.Lateral + math.mul(plan.Rotation, new float3(lateral, 0, 0));
            contact.y = plan.StartRoot.y;
            float3 ankle = contact + AnkleOffset(leg, rotation);
            RollOnToes(plan, leg, footLength, math.radians(ToeOffDegrees), ref ankle, ref rotation);
            float toe = ToeAhead(plan, leg, onTop, footLength);
            float ankleAboveSole = (leg.EndReference - leg.ContactReference).y;
            float limit = s.MantleHipFlexionDegrees + 2f, clearance = .9f * s.MantleKneeClearanceFraction * leg.UpperLength;
            // The swing path keeps its edge clearance only if the limits leave it (nearly) where it is: a foot
            // the limits relocate by more than that clearance (folded under the hips, pushed off the hip
            // sphere) no longer follows the swing and jumps when it is released (2026-11-08 leg pop review).
            float slack = MantleCycle.EdgeClearanceFraction * l;
            const int samples = 24;
            var warp = SwingWarpTable(plan, body, leg, ankle, landingAnkle, toe, ankleAboveSole, .6f, off, on);
            for (int i = 1; i < samples; i++)
            {
                float u = i / (float)samples, t = math.lerp(off, on, u);
                float3 hips = MantleCycle.PelvisPoint(plan, t);
                MantleCycle.SplitPitch(MantleCycle.PitchAt(plan, t), MantleCycle.PelvisShareAt(plan, t), out var pelvis, out float lean);
                float v = SwingWarp(warp, u);
                quaternion footRotation = math.slerp(rotation, onTop, MantleCycle.S(v / .6f));
                float3 p = MantleSwing(plan, body, ankle, landingAnkle, v, toe, ankleAboveSole);
                float3 path = p;
                float3 joint = hips + math.mul(plan.Rotation, math.mul(pelvis, leg.UpperReference - body.HipsReference));
                p = MantleCycle.KeepLegSpan(leg, joint, math.mul(plan.Rotation, pelvis), p,
                    MantleCycle.MinimumLegFraction * l, .95f * math.min(l, leg.Reach));
                for (int pass = 0; pass < 2; pass++)
                {
                    p = MantleCycle.ConstrainLeg(body, s, leg, hips, plan.Rotation, pelvis, lean, p);
                    p = KeepOutOfLedge(plan, p, footRotation, leg, footLength, .02f * l);
                }
                if (!MantleCycle.LegPostureAllowed(body, leg, hips, plan.Rotation, pelvis, lean, p, limit, clearance)) return false;
                if (math.distance(p, path) > slack) return false;
            }
            return true;
        }

        private static float3 AnkleOffset(in UHPALimbData limb, quaternion rotation)
            => math.mul(math.mul(rotation, math.inverse(limb.EndRotationInRoot)), limb.EndReference - limb.ContactReference);

        private static void MantleFeet(in UHPAMantlePlan held, in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s, float t,
            in MantleFrame frame, out UHPAFootGaitOutput left, out UHPAFootGaitOutput right)
        {
            left = MantleFoot(held, m, body, s, t, frame, true);
            right = MantleFoot(held, m, body, s, t, frame, false);
        }

        private static float Hermite01(float p0, float m0, float p1, float m1, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * m1;
        }

        // Swing in the ledge frame. From below the top the ankle first rises in front of the face to a
        // waypoint (toes 0.04 L off the face, sole EdgeClearanceFraction over the top), then arcs over and down
        // onto the target; velocity is continuous through the waypoint. From above the top: a lifted arc.
        private static float3 MantleSwing(in UHPAMantlePlan plan, in UHPABodyData body, float3 from, float3 to, float u,
            float toe, float ankleAboveSole, float uw = .6f)
        {
            float l = body.MinimumLegReach;
            u = math.saturate(u);
            float top = plan.EdgePoint.y;
            float fd = math.dot(from - plan.EdgePoint, plan.Into), td = math.dot(to - plan.EdgePoint, plan.Into);
            float fr = math.dot(from - plan.EdgePoint, plan.Right), tr = math.dot(to - plan.EdgePoint, plan.Right);
            // The waypoint never lies below the start (continuous in a moving start point).
            float wy = math.max(top + ankleAboveSole + MantleCycle.EdgeClearanceFraction * l, from.y);
            float depth, height;
            if (fd < -.02f * l)
            {
                float wd = math.max(-toe - .04f * l, fd);
                // A target in front of the face (the kneeling ankle behind the knee): rise straight to it.
                bool behind = td < wd || to.y < top;
                // ... and no higher than it (the kneeling ankle hangs below the top: rising over the top first
                // folded the leg under the hips and back down).
                if (behind) { wd = math.max(td, fd); wy = math.max(from.y, to.y); }
                float s0 = (wd - fd) / uw, s1 = (td - wd) / (1f - uw);
                float md = s0 * s1 <= 0f ? 0f : math.min(.5f * (s0 + s1), 3f * math.min(s0, s1));
                float rise = (wy - from.y) / uw;
                float my = .25f * rise;
                if (u < uw)
                {
                    float v = u / uw;
                    depth = Hermite01(fd, 0f, wd, md * uw, v);
                    height = Hermite01(from.y, rise * uw, wy, my * uw, v);
                }
                else
                {
                    float v = (u - uw) / (1f - uw);
                    depth = Hermite01(wd, md * (1f - uw), td, 0f, v);
                    // Over the top the knee drives up: the foot arcs above the straight path (hypothesis 0.1 L)
                    // so the knee in front of it stays off the top.
                    height = Hermite01(wy, my * (1f - uw), to.y, -.1f * l, v) + (behind ? 0f : .1f * l * math.sin(math.PI * v) * (1f - v));
                }
            }
            else
            {
                float e = MantleCycle.S(u);
                depth = math.lerp(fd, td, e);
                height = math.lerp(from.y, to.y, e) + math.sin(math.PI * u) * .06f * l;
            }
            // The knee goes up outside the arm: the foot swings a little wide (hypothesis 0.1 L).
            float lateral = math.lerp(fr, tr, MantleCycle.S(u)) + math.sign(tr - plan.Lateral + 1e-6f) * .1f * l * math.sin(math.PI * u);
            float3 p = plan.EdgePoint + plan.Into * depth + plan.Right * lateral;
            p.y = height;
            return p;
        }

        // Timing of a swing along its path (2026-11-08 leg pop review): the native parameter of MantleSwing
        // spends as long rising in front of the face as crossing over the edge, so where the leg turns about
        // the hip (the foot passing under it, the knee swinging from below to above) the knee snapped through
        // in a frame or two. Here elapsed swing time u (0..1) maps to the native parameter so the limb (knee,
        // from the planned pelvis, and ankle) travels its path at an even pace, eased in and
        // out (smoothstep: at rest at both ends). Pure in its inputs, so the plan check and the runtime agree.
        private const int WarpSamples = 16;

        private static FixedList128Bytes<float> SwingWarpTable(in UHPAMantlePlan plan, in UHPABodyData body, in UHPALimbData leg,
            float3 from, float3 to, float toe, float ankleAboveSole, float uw, float off, float on)
        {
            // Cumulative limb path at the native parameters i / WarpSamples.
            var walked = new FixedList128Bytes<float>();
            walked.Add(0f);
            SwingLimb(plan, body, leg, from, to, toe, ankleAboveSole, uw, off, on, 0f, out float3 knee, out float3 ankle);
            for (int i = 1; i <= WarpSamples; i++)
            {
                SwingLimb(plan, body, leg, from, to, toe, ankleAboveSole, uw, off, on, i / (float)WarpSamples, out float3 k, out float3 a);
                walked.Add(walked[i - 1] + math.distance(k, knee) + math.distance(a, ankle));
                knee = k; ankle = a;
            }
            return walked;
        }

        // Native swing parameter at elapsed swing time u.
        private static float SwingWarp(in FixedList128Bytes<float> walked, float u)
        {
            u = math.saturate(u);
            float total = walked[WarpSamples];
            if (u <= 0f || u >= 1f || total <= 1e-6f) return u;
            float goal = u * u * (3f - 2f * u) * total;
            for (int i = 1; i <= WarpSamples; i++)
            {
                if (walked[i] < goal) continue;
                float step = walked[i] - walked[i - 1];
                return (i - 1 + (step > 1e-9f ? (goal - walked[i - 1]) / step : 1f)) / WarpSamples;
            }
            return 1f;
        }

        // Knee and ankle (world) at native swing parameter v, the knee from the planned pelvis at that time.
        private static void SwingLimb(in UHPAMantlePlan plan, in UHPABodyData body, in UHPALimbData leg, float3 from,
            float3 to, float toe, float ankleAboveSole, float uw, float off, float on, float v, out float3 knee, out float3 ankle)
        {
            float t = math.lerp(off, on, v);
            float3 hips = MantleCycle.PelvisPoint(plan, t);
            MantleCycle.SplitPitch(MantleCycle.PitchAt(plan, t), MantleCycle.PelvisShareAt(plan, t), out var pelvis, out _);
            quaternion world = math.mul(plan.Rotation, pelvis);
            float3 joint = hips + math.rotate(world, leg.UpperReference - body.HipsReference);
            ankle = MantleSwing(plan, body, from, to, v, toe, ankleAboveSole, uw);
            knee = MantleCycle.KneePoint(leg, joint, ankle, MantleCycle.KneeBend(leg, ankle - joint, world));
        }

        // Keep the sole points out of the ledge: below the top push the ankle back off the face, above it up.
        private static float3 KeepOutOfLedge(in UHPAMantlePlan plan, float3 ankle, quaternion rotation, in UHPALimbData leg,
            float footLength, float margin)
        {
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float back = 0f, up = 0f;
            for (int point = 0; point < 4; point++)
            {
                float3 p = ankle + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point));
                float depth = math.dot(p - plan.EdgePoint, plan.Into), height = p.y - plan.EdgePoint.y;
                if (depth <= -margin || height >= margin) continue;
                back = math.max(back, depth + margin);
                up = math.max(up, margin - height);
            }
            if (back <= 0f && up <= 0f) return ankle;
            // By the ankle's side of the top plane, not by the shorter push: a foot rising in front of the face
            // with its toes in it was lifted onto the top in one frame when lifting it was the shorter way
            // (2026-11-08 leg pop review).
            return ankle.y >= plan.EdgePoint.y ? ankle + new float3(0, up, 0) : ankle - plan.Into * back;
        }

        // The foot rolls onto its toes before it leaves the floor (toe-off), heel up by this much.
        private const float ToeOffDegrees = 28f, ToeOffSpan = .08f;

        private static void RollOnToes(in UHPAMantlePlan plan, in UHPALimbData leg, float footLength, float angle,
            ref float3 ankle, ref quaternion rotation)
        {
            if (angle <= 0f) return;
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float3 toe = ankle + math.mul(sole, FootClearance.SoleOffset(leg, footLength, 1));
            quaternion roll = math.mul(math.mul(plan.Rotation, quaternion.RotateX(angle)), math.inverse(plan.Rotation));
            ankle = toe + math.mul(roll, ankle - toe);
            rotation = math.mul(roll, rotation);
        }

        private static UHPAFootGaitOutput MantleFoot(in UHPAMantlePlan held, in UHPAMantleState m, in UHPABodyData body, in UHPAGaitSettings s,
            float t, in MantleFrame frame, bool left)
        {
            ref readonly var plan = ref held;
            if (plan.ReferenceDriven != 0) return ReferenceMantleFoot(m, held, body, s, t, frame, left);
            var times = plan.Times;
            var leg = left ? body.LeftLeg : body.RightLeg;
            bool lead = left == (plan.LeadLeft != 0);
            bool pull = plan.KneeFirst != 0;
            float l = body.MinimumLegReach;
            float footLength = s.FootLengthHeightFraction * body.Height;
            float3 up = new float3(0, 1, 0);
            quaternion onTop = GaitMath.FootRotation(plan.Rotation, leg, plan.TopNormal, s);
            float3 landing = lead ? plan.LeadLanding : plan.TrailLanding;
            float3 landingAnkle = landing + AnkleOffset(leg, onTop);
            float ankleAboveSole = (leg.EndReference - leg.ContactReference).y;
            float off = lead ? times.LeadOff : times.TrailOff;
            if ((left ? m.SetLeftEnd : m.SetRightEnd) < 0f) off = 0f;

            // Set foot: where it stands for the push (it may step there first).
            float3 start = left ? m.StartLeftAnkle : m.StartRightAnkle;
            quaternion startRotation = left ? m.StartLeftRotation : m.StartRightRotation;
            float3 set = left ? m.SetLeftAnkle : m.SetRightAnkle;
            quaternion setRotation = left ? m.SetLeftRotation : m.SetRightRotation;
            float setBegin = left ? m.SetLeftStart : m.SetRightStart, setEnd = left ? m.SetLeftEnd : m.SetRightEnd;
            float3 ankle;
            quaternion rotation;
            byte planted = 1;
            float tc = math.min(t, off);
            if (setEnd > 0f && tc < setEnd)
            {
                float u = math.saturate((tc - setBegin) / math.max(setEnd - setBegin, 1e-3f));
                ankle = math.lerp(start, set, MantleCycle.S(u)) + up * (math.sin(math.PI * u) * .06f * l);
                rotation = math.slerp(startRotation, setRotation, MantleCycle.S(u));
                planted = (byte)(u <= 0f ? 1 : 0);
            }
            else { ankle = set; rotation = setRotation; }
            RollOnToes(plan, leg, footLength, off <= 0f ? 0f : math.radians(ToeOffDegrees) * MantleCycle.S((tc - (off - ToeOffSpan)) / ToeOffSpan),
                ref ankle, ref rotation);
            float3 liftoff = ankle;
            quaternion liftoffRotation = rotation;
            float toe = ToeAhead(plan, leg, onTop, footLength);
            if (t >= off)
            {
                planted = 0;
                if (lead)
                {
                    if (pull)
                    {
                        // The kneeling foot trails the shin hanging down the face.
                        CrawlContact.KneelingFoot(leg, out quaternion kneelLocal, out _);
                        quaternion kneel = math.mul(math.mul(plan.Rotation, quaternion.RotateX(-math.radians(MantleCycle.KneelShinDegrees))), kneelLocal);
                        float hold = math.max(times.KneeOff, times.KneeOn + .04f);
                        if (t < times.KneeOn)
                        {
                            // Knee drive: the knee comes up to the chest and lands on the top.
                            float u = SwingWarp(SwingWarpTable(plan, body, leg, liftoff, plan.KneelAnkle, toe, ankleAboveSole, .6f, off, times.KneeOn),
                                (t - off) / (times.KneeOn - off));
                            ankle = MantleSwing(plan, body, liftoff, plan.KneelAnkle, u, toe, ankleAboveSole);
                            rotation = math.slerp(liftoffRotation, kneel, MantleCycle.S(u / .7f));
                        }
                        else if (t < hold) { ankle = plan.KneelAnkle; rotation = kneel; }
                        else if (t < times.LeadOn)
                        {
                            float u = SwingWarp(SwingWarpTable(plan, body, leg, plan.KneelAnkle, landingAnkle, toe, ankleAboveSole, .6f, hold, times.LeadOn),
                                (t - hold) / (times.LeadOn - hold));
                            ankle = MantleSwing(plan, body, plan.KneelAnkle, landingAnkle, u, toe, ankleAboveSole);
                            rotation = math.slerp(kneel, onTop, MantleCycle.S(u / .7f));
                        }
                        else { ankle = landingAnkle; rotation = onTop; planted = 1; }
                    }
                    else if (t < times.LeadOn)
                    {
                        // Knee drive: up in front of the face, over the edge, down onto the top.
                        float u = SwingWarp(SwingWarpTable(plan, body, leg, liftoff, landingAnkle, toe, ankleAboveSole, .6f, off, times.LeadOn),
                            (t - off) / (times.LeadOn - off));
                        ankle = MantleSwing(plan, body, liftoff, landingAnkle, u, toe, ankleAboveSole);
                        rotation = math.slerp(liftoffRotation, onTop, MantleCycle.S(u / .6f));
                    }
                    else { ankle = landingAnkle; rotation = onTop; planted = 1; }
                }
                else if (t < times.TrailOn)
                {
                    // Trail leg: after the push it tucks under the hips with the knee bent, then swings over
                    // the edge and lands as the first walking step.
                    float3 joint = frame.Hip + math.mul(frame.Rotation, math.mul(frame.Pelvis, leg.UpperReference - body.HipsReference));
                    float back = math.radians(MantleCycle.TuckBackDegrees);
                    float reach = MantleCycle.TuckLegFraction * math.min(l, leg.Reach);
                    float3 tuck = joint + (-up * math.cos(back) - plan.Into * math.sin(back)) * reach;
                    tuck.y = math.max(tuck.y, plan.StartRoot.y + ankleAboveSole + .05f * l);
                    // The hanging foot stays in front of the face (its swing starts from there).
                    float tuckDepth = math.dot(tuck - plan.EdgePoint, plan.Into), wall = -toe - .04f * l;
                    if (tuckDepth > wall) tuck -= plan.Into * (tuckDepth - wall);
                    float lift = MantleCycle.S((t - off) / .08f);
                    quaternion hang = math.mul(math.mul(plan.Rotation, quaternion.RotateX(math.radians(25f))), math.mul(math.inverse(plan.Rotation), onTop));
                    float3 hanging = math.lerp(liftoff, tuck, lift);
                    quaternion hangingRotation = math.slerp(liftoffRotation, hang, lift);
                    float swingStart = times.TrailOn - .25f;
                    if (t < swingStart) { ankle = hanging; rotation = hangingRotation; }
                    else
                    {
                        float u = SwingWarp(SwingWarpTable(plan, body, leg, hanging, landingAnkle, toe, ankleAboveSole, .5f, swingStart, times.TrailOn),
                            (t - swingStart) / (times.TrailOn - swingStart));
                        // The foot crosses the edge once the hips have risen into the stand (with the hips lower
                        // the knee in front of the foot would sink onto the top), then steps forward over it.
                        ankle = MantleSwing(plan, body, hanging, landingAnkle, u, toe, ankleAboveSole, .5f);
                        rotation = math.slerp(hangingRotation, onTop, MantleCycle.S(u / .7f));
                    }
                }
                else { ankle = landingAnkle; rotation = onTop; planted = 1; }
            }
            if (planted == 0)
            {
                // A free foot stays between a deeply bent knee (hip-ankle 0.4 L) and a nearly straight leg
                // (0.95 of its reach) from the posed hip joint, then out of the ledge.
                float3 joint = frame.Hip + math.mul(frame.Rotation, math.mul(frame.Pelvis, leg.UpperReference - body.HipsReference));
                ankle = MantleCycle.KeepLegSpan(leg, joint, math.mul(frame.Rotation, frame.Pelvis), ankle,
                    MantleCycle.MinimumLegFraction * l, .95f * math.min(l, leg.Reach));
                // Within the hip flexion limit, the knee clear of the trunk; the ledge keeps the last word
                // only if moving the foot out of it breaks neither (else the posture is constrained again).
                ankle = MantleCycle.ConstrainLeg(body, s, leg, frame.Hip, frame.Rotation, frame.Pelvis, frame.Lean, ankle);
                ankle = KeepOutOfLedge(plan, ankle, rotation, leg, footLength, .02f * l);
                ankle = MantleCycle.ConstrainLeg(body, s, leg, frame.Hip, frame.Rotation, frame.Pelvis, frame.Lean, ankle);
                ankle = KeepOutOfLedge(plan, ankle, rotation, leg, footLength, .02f * l);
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
