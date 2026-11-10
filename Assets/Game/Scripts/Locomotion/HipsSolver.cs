using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Where the pelvis sits and how it is tilted. Everything this returns is an offset in the
    /// character's own frame — the caller adds it to the capsule, which is the part that must never
    /// be quantised.
    /// </summary>
    public class HipsSolver
    {
        public struct Result
        {
            /// <summary>Height above the ground plane, already including the ankle offset.</summary>
            public float Height;

            /// <summary>Sideways offset along the character's right vector.</summary>
            public float LateralOffset;

            /// <summary>Degrees about the character's own right (pitch) and forward (roll).</summary>
            public float Pitch;
            public float Roll;

            /// <summary>Degrees the torso trails the intended facing. Bounded by
            /// <c>maxYawLagDegrees</c>, never the full circle.</summary>
            public float YawLag;

            /// <summary>
            /// Straight-line interpolation between two solves, for the torso's ride across one
            /// pose cell.
            ///
            /// The solve itself runs on the 12 fps pose grid with the feet — that is design/12's
            /// quantisation and it stays. But the pelvis ROTATION is a lever the whole upper body
            /// hangs off: one degree of held pitch released as a step is a visible kick at the
            /// head, 0.7 m up this rig, where the same degree eased over the cell is nothing. So
            /// the caller tweens what it APPLIES between the previous solve and the current one
            /// while still solving on the grid — the eighth play test's "туловище, голова и руки
            /// дергаются".
            ///
            /// Plain Lerp on every channel, no easing: the cell is 83 ms, a curve inside it is
            /// invisible, and monotone linearity is what keeps the tween from overshooting a
            /// squat or a lean between two solves. Angles are small by construction (both ends
            /// are clamped solver output, |YawLag| under maxYawLagDegrees), so LerpAngle's wrap
            /// handling would never trigger — plain Lerp keeps it exact.
            /// </summary>
            public static Result Tween(Result from, Result to, float t)
            {
                // Exact at the ends, not merely within a ulp: a + (b - a) can land one bit off b
                // when the subtraction rounds, and torsoSmoothing 0 promises the held solve
                // BIT-exactly — it is the old stepped behaviour, not a float that resembles it.
                if (t <= 0f)
                {
                    return from;
                }

                if (t >= 1f)
                {
                    return to;
                }

                return new Result
                {
                    Height = Mathf.Lerp(from.Height, to.Height, t),
                    LateralOffset = Mathf.Lerp(from.LateralOffset, to.LateralOffset, t),
                    Pitch = Mathf.Lerp(from.Pitch, to.Pitch, t),
                    Roll = Mathf.Lerp(from.Roll, to.Roll, t),
                    YawLag = Mathf.Lerp(from.YawLag, to.YawLag, t),
                };
            }
        }

        private float squat;
        private float yawLag;

        /// <summary>
        /// Whether <see cref="yawLag"/> holds a real world yaw yet. It stores an <em>absolute</em>
        /// angle, so there is no neutral value to start it at: zero means "the torso faces world
        /// +Z", which is a lie on any character that is not, and the character is spawned yawed in the
        /// test scene. Seeding on the first <see cref="Solve"/> instead lets <see cref="Reset"/>
        /// stay argument-less while still coming back facing the right way.
        /// </summary>
        private bool yawSeeded;

        public void Reset()
        {
            squat = 0f;
            yawLag = 0f;
            yawSeeded = false;
        }

        /// <summary>
        /// One pose of the pelvis.
        ///
        /// <para><b>Time.</b> <paramref name="secondsSinceLastSolve"/> is exactly that: wall time
        /// elapsed since the previous call, not the render frame's <c>Time.deltaTime</c>. Two
        /// integrators consume it — the yaw-lag exponential and the squat recovery — and the caller
        /// only invokes this on <see cref="PoseClock"/> ticks, i.e. 12 times a second while the game
        /// renders at 60 or 144. Hand it one render frame and every time constant here runs slow by
        /// the framerate ratio: <c>yawLagTime</c> 0.12 s behaves as 0.6 s at 60 fps and as 1.44 s at
        /// 144, so the gait's feel would change with the player's monitor. A caller that ticks must
        /// accumulate <c>Time.deltaTime</c> between ticks and pass the accumulated total.</para>
        ///
        /// <para><b>Foot frame.</b> <paramref name="leftFootOffset"/> and
        /// <paramref name="rightFootOffset"/> are each <em>ankle</em> position minus the ground
        /// point under the body — the frame every foot in this system is already in, since
        /// <see cref="FootTarget.Resolve"/> returns <c>point + normal * ankleHeight</c> and
        /// <c>FootPlanner</c> carries it through untouched. On flat ground their vertical part is
        /// one <see cref="RigMetrics.AnkleHeight"/>, not zero. The rest height below is converted
        /// into that same frame; see <see cref="HipsHeight.Solve"/> for what mixing the two costs.
        ///
        /// Whole offsets and not just heights, because the reach envelope is two-dimensional and
        /// this solver is the only place both halves are known. The horizontal part of each offset
        /// is what the vertical part is allowed to be — see <see cref="RestHeightFor"/>, and
        /// <see cref="HipsHeight.Solve(float,float,float,float,float)"/> for the slope case that
        /// one shared rest height cannot express.</para>
        /// </summary>
        public Result Solve(
            float secondsSinceLastSolve,
            Vector3 leftFootOffset,
            Vector3 rightFootOffset,
            Vector3 acceleration,
            Vector3 facing,
            float landingImpact,
            float stepPhase,
            float strideLength,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            float bobScale,
            float hipsDescentFactor,
            float leanPerAccel,
            float maxLeanDegrees,
            float yawLagTime,
            float maxYawLagDegrees,
            float squatFactorPerImpact,
            float squatRecoveryTime,
            float extraForeAft = 0f)
        {
            // The lean and the yaw lag are solved first because the reach envelope below has to pay
            // for them: they are applied by rotating the Hips bone, and the UpperLeg joints hang off
            // it. Nothing else about their order changed — both integrators still consume
            // secondsSinceLastSolve exactly once.
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;
            Vector3 planar = Vector3.ProjectOnPlane(acceleration, Vector3.up);

            // Returned as angles about the character's own axes. The caller must apply them in the
            // character's frame — applying them about world axes only looks right when the
            // character happens to face +Z, and inverts at 180 degrees of yaw.
            float pitch = Mathf.Clamp(Vector3.Dot(planar, facing.normalized) * leanPerAccel,
                                      -maxLeanDegrees, maxLeanDegrees);
            float roll = Mathf.Clamp(Vector3.Dot(planar, right) * leanPerAccel,
                                     -maxLeanDegrees, maxLeanDegrees);

            float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

            // Seeded from the facing the solver was handed, never from world +Z. yawLag is an
            // absolute world yaw, so a zero start means "the torso faces +Z" and the first Solve
            // returns a lag of -targetYaw: on a character spawned yawed that is up to 180 degrees
            // of pelvis twist applied as a snap and then unwound over yawLagTime. It fires at spawn
            // and again on every hips.Reset(), i.e. every time the rig resumes from a suppressed
            // full-body clip.
            if (!yawSeeded)
            {
                yawLag = targetYaw;
                yawSeeded = true;
            }

            yawLag = Mathf.LerpAngle(
                yawLag, targetYaw,
                1f - Mathf.Exp(-secondsSinceLastSolve / Mathf.Max(yawLagTime, 1e-3f)));

            // Bounded on the stored angle rather than on the way out. Mathf.DeltaAngle happily
            // returns the full +/-180, and the caller applies it as a rotation of the Hips bone, so
            // an unbounded lag is a torso wrung round backwards. Clamping only the returned value
            // would leave the excess banked in the state, to be unwound through afterwards;
            // clamping the state means a fast mouse flick simply drags the torso along.
            float bound = Mathf.Abs(maxYawLagDegrees);
            float lag = Mathf.Clamp(Mathf.DeltaAngle(targetYaw, yawLag), -bound, bound);
            yawLag = targetYaw + lag;

            // Peak fore-aft offset of a planted foot from the hips, which is the offset the reach
            // envelope has to be solved for — and it is the whole step interval, not half of it.
            // FootPlanner.BeginStep plants at StridePhase.StepInterval(steppingStride) ahead of the
            // hips and the foot then holds that world position for one full stride of travel, so it
            // leaves stance the same distance behind: the excursion runs from +StepInterval to
            // -StepInterval and both ends are extremes. Halve it and the pelvis stands 0.5023
            // instead of 0.4736 on this rig, the chain is asked to span 0.4805 against a ReachLimit
            // of 0.4540 at plant and at lift-off, and TwoBoneIk answers that by straightening —
            // locked knees and a stance foot sliding off its world target, with nothing logged.
            //
            // The stride the planner actually steps at is the tuned one skewed by that side's
            // WrongnessProfile scale, and the longer foot is the one that binds; FootPlanner names
            // StepInterval(strideLength * max(sL, sR)) as the number to solve for. That is why the
            // profile is a parameter here rather than only in LateralSway.
            float steppingStride = strideLength * Mathf.Max(
                Mathf.Max(wrongness.LeftStrideScale, wrongness.RightStrideScale), 0f);

            // Plus whatever the planner lets a planted foot trail BEYOND the interval — the
            // crossing gate's allowance and its cross margin, handed in by the caller as
            // extraForeAft. Budget without it and the deep-trailing foot exceeds the designed
            // horizontal every step: the measured offset wins, this ceiling chases it down, and
            // the pelvis dives and pops once per footfall — the "подпрыгивает" the tester saw.
            // Budgeted, the ceiling is a constant of the gait and the pelvis stays level; a foot
            // past even this budget is the clamp's to slide, which on a dragging corpse is the
            // look being asked for.
            float foreAft = StridePhase.StepInterval(steppingStride) + Mathf.Max(extraForeAft, 0f);

            // LateralSway walks the pelvis sideways while the planted foot stays put, so its
            // amplitude is horizontal offset from the same envelope and has to be paid for out of
            // it. Combined as a hypotenuse: conservative, since the two peaks need not coincide,
            // and cheap — 0.0032 m of extra squat at wrongness 1.
            float lateralSway = metrics.Scaled(Mathf.Abs(wrongness.LateralSwayFactor));
            float horizontalReach = Mathf.Sqrt(foreAft * foreAft + lateralSway * lateralSway);

            // The foot targets sit one AnkleHeight above the ground and the reach envelope is rooted
            // at the UpperLeg joint, not the Hips bone. HipsHeightForReach folds both in. LegLength
            // is NOT this number: on this rig RestLegSpan is 0.4616 against a ReachLimit of 0.4540,
            // so standing at LegLength is already 1.7% beyond what the chain can span, before any
            // stride is added — and TwoBoneIk answers an out-of-range target by straightening, so
            // the feet would slide off their world targets with nothing logged.
            //
            // Solved per foot, because the envelope is two-dimensional and the two feet are not at
            // the same horizontal offset once the ground stops being flat — and because the pelvis
            // rotation this solve is about to return moves the two UpperLeg joints in opposite
            // directions, so a single shared reserve is wrong for both of them. See JointShift.
            Vector3 leftShift = JointShift(metrics, right, facing, pitch, -roll, lag, true);
            Vector3 rightShift = JointShift(metrics, right, facing, pitch, -roll, lag, false);

            // Each foot is measured from its own hip, half a stance either side of the ground point.
            // Both the foot target and the UpperLeg joint carry that same offset — FootPlanner and
            // RestStance build it from Cross(up, facing) * StanceWidth/2 exactly as this does — so
            // it cancels, and charging it as reach instead costs 0.182 m of horizontal budget
            // against a stride budget of 0.1817, i.e. it more than doubles the number the envelope
            // is solved for and crouches the pelvis 0.042 m on flat ground for nothing.
            Vector3 side = right * (metrics.StanceWidth * 0.5f);
            Vector3 leftFromHip = leftFootOffset + side;
            Vector3 rightFromHip = rightFootOffset - side;

            // One flag for both feet, off the deeper one. A quarter ankle of depth separates "the
            // terrain stepped down" from "the gait is trailing on the flat". The moment either
            // foot is on lower ground the whole solve reverts to following the feet's true
            // horizontals — the step-down was committed by FootPlanner.StepDownBudget against a
            // pelvis that follows, and the following of the UPPER foot is part of what pays for
            // the drop (its ceiling is what lets the pelvis low enough to hand the deep foot its
            // reach). On the flat, following is exactly the per-footfall pelvis dive of the
            // seventh play test, so there the ceilings hold at the design — see
            // HorizontalFromJoint.
            bool terrainDrop =
                Mathf.Min(leftFootOffset.y, rightFootOffset.y) < -metrics.AnkleHeight * 0.25f;

            float leftRest = RestHeightFor(metrics, leftFromHip, horizontalReach, leftShift, terrainDrop);
            float rightRest = RestHeightFor(metrics, rightFromHip, horizontalReach, rightShift, terrainDrop);

            // The descent limit is the caller's, not a constant, because FootPlanner.StepDownBudget
            // takes the same factor and commits to step-downs sized by it: "pass the two different
            // numbers and the planner commits to holes the hips refuse to descend into". Buried
            // here as Scaled(0.4f) it was a value nobody could see and nothing could enforce. What
            // the caller passes is itself derived — see SlopeBudget.DescentFactor for why a budget
            // short of the ramp's own ceiling spread manufactures the over-reach it exists to stop.
            float solved = HipsHeight.Solve(
                leftFootOffset.y, leftRest, rightFootOffset.y, rightRest,
                metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f)));

            // Two footfalls per stride, so two compressions: the bob runs at step frequency.
            // Running it once per stride puts it at exactly the period of the left/right stride
            // asymmetry from WrongnessProfile, and the two would beat against each other.
            //
            // Downward only, and phase-locked to the stance. HipsHeightForReach is a ceiling —
            // RigMetrics calls it "the highest the Hips bone may stand" — not a mean, so a
            // symmetric sine spends headroom nothing reserved.
            //
            // The phase is the other half of it, and it is not free. The footfall is the one moment
            // the annulus has no room at EITHER end: the two feet are a whole step interval apart,
            // so the trailing one sits on the far limit, and the leading one is directly under its
            // own hip, which is the closest it ever comes to the fold limit. Halfway between
            // footfalls both feet are gathered under the body — 0.35 of an interval out at this
            // gait's duty — and on a 48 degree ramp there is 0.24 m of room to come down. So the
            // crest goes at the footfall and the trough halfway between. That is also what the
            // pelvis has to do anyway: HipsHeight.Solve hangs it off the lower foot and that
            // ceiling is itself a sawtooth peaking mid-step, so a bob in this phase smooths the
            // sawtooth instead of doubling it.
            //
            // A free-running oscillator gets this right only by accident. The old sine put its
            // trough at three quarters of a step and still spent 0.0260 m at the footfall, which on
            // a 48 degree ramp leaves the leading foot 0.0138 inside the fold radius — the shin
            // laid flat back along the thigh, once per step, with nothing logged.
            float bob = -0.5f * BobAmplitude(metrics, horizontalReach, bobScale)
                        * (1f - Mathf.Cos(stepPhase * Mathf.PI * 2f * StridePhase.StepsPerStride));

            // Recovery first, impulse second, and the order is the whole of it. Added first and
            // then decayed over secondsSinceLastSolve, the impulse is charged the time that elapsed
            // BEFORE it existed — and the caller only invokes this on PoseClock ticks, so that is
            // up to 1/12 s. The rendered depth then depended on where inside the pose cell the
            // touchdown happened to fall, anywhere from the full amplitude down to exactly nothing,
            // which is not a landing that reads badly, it is a landing that reads differently every
            // time. Decayed first, the impulse is whole for at least the cell it lands in and the
            // depth is a function of the impact alone.
            //
            // Exponential, with squatRecoveryTime as an actual time constant — the same integrator
            // as the yaw lag above, and for the same reason. It replaces
            // MoveTowards(..., dt / squatRecoveryTime * Scaled(0.3f)), which is a constant RATE of
            // Scaled(0.3)/0.25 = 0.6229 m/s: squatRecoveryTime meant "how long a 0.1557 m squat
            // takes to come back", and 0.1557 m is a depth nothing in this system can produce. The
            // deepest landing DebugMover can deliver is its clamped terminal 4.7238 m/s times
            // Scaled(squatFactorPerImpact) = 0.0490 m, so every real squat was gone in 0.079 s —
            // and one pose cell of that rate is 0.0519 m, larger than the deepest squat, which is
            // why the recovery could erase an impulse inside the same call that added it. Nothing
            // else read Scaled(0.3f) and nothing derived it; it is deleted with the rate it scaled.
            squat *= Mathf.Exp(-secondsSinceLastSolve / Mathf.Max(squatRecoveryTime, 1e-3f));
            if (Mathf.Abs(squat) < 1e-6f)
            {
                squat = 0f;
            }

            squat += landingImpact * metrics.Scaled(squatFactorPerImpact);

            // The annulus has two ends and until now only one of them was enforced. `solved` is a
            // ceiling; the bob and the squat then walk down from it with nothing underneath, and on
            // a ramp the ceiling is already the LOW foot's, so every millimetre of that descent
            // comes out of the HIGH foot's fold margin — which on this rig is 0.1888, 40% of the
            // whole chain, because the thigh is 2.33x the shin. TwoBoneIk answers a target inside
            // it by laying the shin flat back along the thigh and leaving the foot short of its
            // world target, as silently as it answers the far end by straightening.
            //
            // The floor never raises the pelvis above `solved`: where the two conflict there is no
            // legal height at all, and that is a ramp SlopeBudget.MaxDegrees should have refused
            // rather than something to resolve here. Min() says so rather than letting a fold floor
            // push a leg out through the far end instead.
            float floor = Mathf.Min(
                HipsHeight.Floor(
                    leftFootOffset.y, FoldHeightFor(metrics, leftShift),
                    rightFootOffset.y, FoldHeightFor(metrics, rightShift)),
                solved);

            return new Result
            {
                Height = Mathf.Max(solved + bob - squat, floor),
                LateralOffset = 0f,
                Pitch = pitch,
                Roll = -roll,
                YawLag = lag,
            };
        }

        /// <summary>
        /// How far the pelvis rises and falls across one step, derived rather than tuned.
        ///
        /// It is the reach envelope's own breathing: <c>HipsHeightForReach</c> at a foot gathered
        /// under its hip against the same function at a foot at the end of its stroke. On this rig
        /// that is <c>0.5115 - 0.4736 = 0.0379</c> m — inside design/12's own read of spec 11's
        /// 5–8 cm of pelvic sway rescaled to this character ("при LegLength 0.5191 против
        /// человеческих ~0.9 то же ощущение даёт ≈3–4.6 см").
        ///
        /// Derived because a tuned amplitude has nothing to be right against. Spec 12's
        /// <c>bobFactor 0.1</c> is <c>Scaled(0.1) = 0.0519</c>, which is 37% more travel than the
        /// envelope has between those two poses, and every millimetre of the excess is spent out of
        /// the fold margin at the one moment — the footfall — when a foot is directly under its own
        /// hip. <paramref name="scale"/> survives as a dimensionless 0..1 dial on that derived
        /// travel, so the bench can still turn the bob off, and design/12's rule that only factors
        /// are edited in the inspector still holds — but the metre it scales is now measured off
        /// the rig like every other length in this system.
        /// </summary>
        private static float BobAmplitude(RigMetrics metrics, float horizontalReach, float scale)
        {
            float headroom = metrics.HipsHeightForReach(0f)
                             - metrics.HipsHeightForReach(Mathf.Abs(horizontalReach));
            return Mathf.Max(headroom, 0f) * Mathf.Clamp01(scale);
        }

        /// <summary>
        /// The highest the hips may stand above <em>this</em> foot: the vertical half of the reach
        /// envelope at the horizontal offset the foot is actually at.
        ///
        /// <paramref name="designedHorizontal"/> is a floor on that offset and not merely a
        /// fallback. The foot is planted half a stepping stride ahead and holds its world position
        /// for a full stride of travel, so its offset sweeps the whole interval and the solve has to
        /// stand up until the next one — which is at most one pose cell away, and one footfall away
        /// at worst, because <c>FootPlanner.Stepped</c> forces a sample the frame a step fires.
        /// Read the instantaneous offset alone and the pelvis rises at mid-stance, where the foot is
        /// under it, then has nowhere to go when the same foot reaches the back of its stroke.
        ///
        /// The measured offset only ever wins by exceeding the designed one, which is the case the
        /// flat-ground budget cannot see: the ankle offset goes along the surface normal, so a ramp
        /// pushes the foot horizontally by <c>AnkleHeight * sin(theta)</c> — 0.0389 m at 40 degrees
        /// and 0.0463 m at 50 on this rig, against a stride budget of 0.1817 m that
        /// <see cref="RigMetrics.RestLegSpan"/> already documents as having zero margin.
        ///
        /// HipsHeightForReach returns a hips-above-SOLE height: it has already added AnkleHeight.
        /// The offsets arriving here are ankles, so it is converted into the ankle frame by taking
        /// that offset back out. Leave it in and the ankle is counted twice — +0.0605 m, which alone
        /// puts the UpperLeg-to-ankle span at 0.5053 at mid-stance with zero stride, 9.1% past the
        /// entire LegChain, i.e. both legs bar-straight permanently.
        ///
        /// <paramref name="jointShift"/> is where the pelvis rotation puts <em>this</em> joint, and
        /// it is applied to the geometry rather than reserved out of the limit — see
        /// <see cref="JointShift"/>.
        /// </summary>
        /// <param name="footFromHip">The foot's offset from <em>its own</em> hip, not from the
        /// body's centre line — see the call site.</param>
        private static float RestHeightFor(
            RigMetrics metrics, Vector3 footFromHip, float designedHorizontal, Vector3 jointShift,
            bool followActual)
        {
            return metrics.HipsHeightForReach(
                       HorizontalFromJoint(footFromHip, designedHorizontal, jointShift, followActual))
                   - metrics.AnkleHeight - jointShift.y;
        }

        /// <summary>
        /// The floor to <see cref="RestHeightFor"/>'s ceiling: the least the hips may stand above
        /// this foot before <see cref="TwoBoneIk"/> folds the shin back along the thigh. Same frame,
        /// same conversions, same joint shift — it is the other root of the same quadratic.
        ///
        /// Solved at a horizontal offset of <em>zero</em>, and that is the exact mirror of
        /// <c>designedHorizontal</c> on the reach side rather than an omission. A larger horizontal
        /// offset makes the far end harder and the near end easier, so the ceiling has to hold for
        /// the widest the foot gets and the floor for the narrowest — and the narrowest is zero. A
        /// planted foot lands at <c>+StepInterval</c> from its own hip and leaves stance at
        /// <c>-StepInterval</c>, so its offset decreases monotonically to zero over the first half
        /// of its stance: the stroke carries it straight INTO the fold, not out and away from it.
        ///
        /// Reading the instantaneous offset instead is stale the moment it is read.
        /// <c>ProceduralRig</c> holds this solve and the foot targets on a 12 fps
        /// <see cref="PoseClock"/> while <c>ApplyHips</c> keeps the pelvis's horizontal on the
        /// capsule every frame — it overwrites only <c>.y</c> — so the body walks 0.0333 m out from
        /// under the solve before the next one is made. That one cell of drift spent the whole
        /// margin: 0.1795 from the joint at the derived slope cap, and 0.1736 at 40 degrees downhill
        /// with a landing squat and 25 degrees of yaw lag, against <see cref="TwoBoneIk"/>'s own
        /// clamp of <c>|Thigh - Shin|</c> = 0.1851. Past it the shin is laid flat back along the
        /// thigh and the foot is left up to 1.2 cm short of its world target, silently:
        /// <see cref="ReachEnvelope.Clamp"/> deliberately does not clamp the near end.
        /// </summary>
        private static float FoldHeightFor(RigMetrics metrics, Vector3 jointShift)
        {
            return metrics.HipsHeightForFold(0f) - metrics.AnkleHeight - jointShift.y;
        }

        /// <summary>
        /// Worst horizontal distance from this foot's <c>UpperLeg</c> joint to the foot, over the
        /// whole stroke the foot still has to travel before the next solve.
        ///
        /// <paramref name="designedHorizontal"/> is a floor on that distance and not merely a
        /// fallback — see <see cref="RestHeightFor"/>'s remarks. The joint shift enters it as a
        /// length added to the designed sweep rather than subtracted from it: which way round the
        /// two point at any instant depends on where in the stroke the foot is, and the ceiling has
        /// to hold for all of it.
        /// </summary>
        private static float HorizontalFromJoint(
            Vector3 footFromHip, float designedHorizontal, Vector3 jointShift, bool followActual)
        {
            Vector3 planarShift = Vector3.ProjectOnPlane(jointShift, Vector3.up);
            float designed = Mathf.Abs(designedHorizontal) + planarShift.magnitude;

            // On the body's own plane the designed horizontal EXACTLY — never the measured one.
            // This used to be max(actual, designed) unconditionally, which let a foot beyond the
            // designed offset pull the pelvis ceiling down after itself: with the crossing gate
            // and the cross margin the trailing foot exceeds the design on EVERY step, so the
            // pelvis dove ~0.13 m at each footfall and popped back on the lift — measured on the
            // bench as 30 pelvis jumps over 20 mm in 40 seconds, up to 130 mm inside three frames,
            // the "постоянно дёргается" of the seventh play test. A trailing foot skating its last
            // centimetres of stance is ReachEnvelope.Clamp's to slide, and that slide is the
            // shuffle this character wants anyway.
            //
            // followActual is the terrain exception, decided by RestHeightFor off the foot's depth:
            // a foot the planner committed onto LOWER ground is not a trailing foot, and a ceiling
            // that ignores its true horizontal strands the commit out of reach.
            if (!followActual)
            {
                return designed;
            }

            Vector3 planarFoot = Vector3.ProjectOnPlane(footFromHip, Vector3.up);
            float actual = (planarFoot - planarShift).magnitude;

            return Mathf.Max(actual, designed);
        }

        /// <summary>
        /// Where the pelvis rotation this solve is about to return actually puts one <c>UpperLeg</c>
        /// joint, as a displacement from where it sits unrotated.
        ///
        /// The caller rotates the <c>Hips</c> bone by <see cref="Result.Pitch"/>,
        /// <see cref="Result.Roll"/> and <see cref="Result.YawLag"/> — in that order, about the
        /// character's own right, forward and up — and the joints are children of that bone: they
        /// are the roots the IK solves each leg from, and they ride round with it. Nothing else
        /// accounts for that, and the envelope is solved with zero margin, so on this rig 25 degrees
        /// of yaw lag swinging the joints 0.079 fore-aft is the difference between a reachable
        /// stance and a locked knee with the foot off its world target.
        ///
        /// <em>Applied, not reserved.</em> It used to be a scalar — three chords summed and handed
        /// to both feet — and that is wrong twice over. It is wrong per foot, because a roll drops
        /// one joint and raises the other and a yaw lag swings one forward and one back, so each
        /// leg was charged for the other's excursion as well as its own. And it is wrong per axis,
        /// because a displacement only costs reach to the extent it runs along the line from the
        /// joint to its own foot target; a yaw lag mostly runs across that line. Together they cost
        /// 0.1231 m of reserve at 14 degrees of roll and 25 of yaw lag, which crouches the pelvis
        /// 0.1396 m — 27% of LegLength, for as long as a turn key is held. The same pose worked out
        /// from the actual joint positions costs 0.0434 m of pelvis, and that much is real geometry:
        /// a twisted pelvis really does splay the legs.
        ///
        /// Returned in world axes, which is the frame the foot offsets arrive in.
        /// </summary>
        private static Vector3 JointShift(
            RigMetrics metrics, Vector3 right, Vector3 facing,
            float pitch, float roll, float yawLag, bool isLeft)
        {
            // The joint's own offset from the Hips bone. HipToJointDrop is signed hips-minus-joint,
            // so the joint sits -HipToJointDrop above the bone: -0.0030 here, i.e. three millimetres
            // ABOVE it, which is why the pelvis buys this leg no reach at all.
            Vector3 rest = right * (metrics.StanceWidth * 0.5f * (isLeft ? -1f : 1f))
                           + Vector3.up * -metrics.HipToJointDrop;

            Quaternion lean = Quaternion.AngleAxis(pitch, right)
                              * Quaternion.AngleAxis(roll, facing)
                              * Quaternion.AngleAxis(yawLag, Vector3.up);

            return lean * rest - rest;
        }

        /// <summary>
        /// Sideways wander of the pelvis, the LateralSwayFactor half of the wrongness profile.
        /// Separated from Solve so the sway rides the same step phase as the bob without Solve
        /// needing to return two offsets — but its amplitude is still charged to the reach envelope
        /// inside Solve, because the pelvis moving sideways is horizontal offset from a planted
        /// foot exactly as the stride is.
        /// </summary>
        public static float LateralSway(float stepPhase, RigMetrics metrics, WrongnessProfile wrongness)
        {
            return Mathf.Sin(stepPhase * Mathf.PI * 2f) * metrics.Scaled(wrongness.LateralSwayFactor);
        }
    }
}
