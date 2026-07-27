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
        }

        private float squat;
        private float yawLag;

        /// <summary>
        /// Whether <see cref="yawLag"/> holds a real world yaw yet. It stores an <em>absolute</em>
        /// angle, so there is no neutral value to start it at: zero means "the torso faces world
        /// +Z", which is a lie on any character that is not, and the zombie is spawned yawed in the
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
            float bobFactor,
            float hipsDescentFactor,
            float leanPerAccel,
            float maxLeanDegrees,
            float yawLagTime,
            float maxYawLagDegrees,
            float squatFactorPerImpact,
            float squatRecoveryTime)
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
            float foreAft = StridePhase.StepInterval(steppingStride);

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
            // the same horizontal offset once the ground stops being flat.
            float reachMargin = JointExcursion(metrics, pitch, roll, lag);

            // Each foot is measured from its own hip, half a stance either side of the ground point.
            // Both the foot target and the UpperLeg joint carry that same offset — FootPlanner and
            // RestStance build it from Cross(up, facing) * StanceWidth/2 exactly as this does — so
            // it cancels, and charging it as reach instead costs 0.182 m of horizontal budget
            // against a stride budget of 0.1817, i.e. it more than doubles the number the envelope
            // is solved for and crouches the pelvis 0.042 m on flat ground for nothing.
            Vector3 side = right * (metrics.StanceWidth * 0.5f);
            float leftRest = RestHeightFor(metrics, leftFootOffset + side, horizontalReach, reachMargin);
            float rightRest = RestHeightFor(metrics, rightFootOffset - side, horizontalReach, reachMargin);

            // The descent limit is the caller's, not a constant, because FootPlanner.StepDownBudget
            // takes the same factor and commits to step-downs sized by it: "pass the two different
            // numbers and the planner commits to holes the hips refuse to descend into". Buried
            // here as Scaled(0.4f) it was a value nobody could see and nothing could enforce.
            float solved = HipsHeight.Solve(
                leftFootOffset.y, leftRest, rightFootOffset.y, rightRest,
                metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f)));

            // Two footfalls per stride, so two compressions: the bob runs at step frequency.
            // Running it once per stride puts it at exactly the period of the left/right stride
            // asymmetry from WrongnessProfile, and the two would beat against each other.
            //
            // Downward only. HipsHeightForReach is a ceiling — RigMetrics calls it "the highest the
            // Hips bone may stand" — and not a mean, so a symmetric sine spends headroom that
            // nothing reserved: +Scaled(bobFactor) = +0.0519 m at spec 12's bobFactor 0.1, which on
            // the up half of every step cycle needs a span of 0.5020 against a ReachLimit of 0.4540.
            // Read bobFactor as the full travel below the ceiling instead, which is also how spec
            // 12's table reads it ("hipsBob = bobFactor x LegLength, ~0.05 at factor 0.1"). The
            // landing squat below is already one-sided for the same reason.
            float bob = (Mathf.Sin(stepPhase * Mathf.PI * 2f * StridePhase.StepsPerStride) - 1f)
                        * 0.5f * metrics.Scaled(bobFactor);

            squat += landingImpact * metrics.Scaled(squatFactorPerImpact);
            squat = Mathf.MoveTowards(
                squat, 0f,
                secondsSinceLastSolve / Mathf.Max(squatRecoveryTime, 1e-3f) * metrics.Scaled(0.3f));

            return new Result
            {
                Height = solved + bob - squat,
                LateralOffset = 0f,
                Pitch = pitch,
                Roll = -roll,
                YawLag = lag,
            };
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
        /// </summary>
        /// <param name="footFromHip">The foot's offset from <em>its own</em> hip, not from the
        /// body's centre line — see the call site.</param>
        private static float RestHeightFor(
            RigMetrics metrics, Vector3 footFromHip, float designedHorizontal, float reachMargin)
        {
            float actual = Vector3.ProjectOnPlane(footFromHip, Vector3.up).magnitude;
            return metrics.HipsHeightForReach(Mathf.Max(actual, designedHorizontal), reachMargin)
                   - metrics.AnkleHeight;
        }

        /// <summary>
        /// How far the pelvis rotation this solve is about to return swings the <c>UpperLeg</c>
        /// joints, which is a length the reach envelope has to reserve.
        ///
        /// The caller rotates the <c>Hips</c> bone by <see cref="Result.Pitch"/>,
        /// <see cref="Result.Roll"/> and <see cref="Result.YawLag"/>, and the joints are children
        /// of that bone: they are the roots the IK solves each leg from, and they ride round with
        /// it. Nothing else charges for that. The envelope below is solved with zero margin — its
        /// own comment says "both ends are extremes" — so on this rig, where the joints sit
        /// StanceWidth/2 = 0.182 either side of the hips centre, 14 degrees of roll moves one of
        /// them 0.044 and the chain is asked for <c>sqrt((0.4161 + 0.044)^2 + 0.1817^2) = 0.494</c>
        /// against a ReachLimit of 0.4540 and a LegChain of 0.4633 — past the whole chain, where
        /// <see cref="RigMetrics.RestLegSpan"/> already documents 1.7% as too much. 25 degrees of
        /// yaw lag swings the same joints 0.079 fore-aft for the same result. TwoBoneIk answers an
        /// out-of-range target by straightening, so the visible failure is a locked knee and the
        /// stance foot silently off its world target on every turn and every acceleration.
        ///
        /// Solved from the angles rather than from their maxima so the reserve is spent only while
        /// the pelvis is actually tilted: charging <c>maxLeanDegrees</c> twice plus
        /// <c>maxYawLagDegrees</c> unconditionally would leave the character in a permanent 3 cm
        /// crouch it never gets out of.
        ///
        /// Per axis, because only the part of the joint offset perpendicular to the rotation axis
        /// moves at all. Pitch turns about the character's right, which is the line the two joints
        /// lie on, so only their <see cref="RigMetrics.HipToJointDrop"/> off that line swings —
        /// 0.003 here, i.e. nothing, and lumping it in with the others would buy a needless 4 cm of
        /// squat under plain forward acceleration. Roll about the facing and yaw about up both
        /// swing the full lateral arm. The three are summed rather than composed: displacements
        /// add by the triangle inequality, so the sum is an upper bound, and an upper bound is
        /// exactly what a reservation needs.
        /// </summary>
        private static float JointExcursion(RigMetrics metrics, float pitch, float roll, float yawLag)
        {
            float lateral = Mathf.Abs(metrics.StanceWidth) * 0.5f;
            float rise = Mathf.Abs(metrics.HipToJointDrop);
            float radius = Mathf.Sqrt(lateral * lateral + rise * rise);

            return Chord(rise, pitch) + Chord(radius, roll) + Chord(lateral, yawLag);
        }

        /// <summary>Straight-line travel of a point <paramref name="radius"/> away from an axis
        /// when it is turned <paramref name="degrees"/> about that axis.</summary>
        private static float Chord(float radius, float degrees)
        {
            return 2f * radius * Mathf.Sin(0.5f * Mathf.Abs(degrees) * Mathf.Deg2Rad);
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
