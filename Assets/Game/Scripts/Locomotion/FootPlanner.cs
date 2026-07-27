using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Which foot is planted, which is swinging, and how far through. Every decision delegates to
    /// LocomotionMath; this class is the state around it.
    /// </summary>
    public class FootPlanner
    {
        public struct Foot
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Vector3 SwingFrom;
            public Vector3 SwingFromNormal;
            public Vector3 SwingTo;
            public Vector3 SwingToNormal;
            public float SwingProgress;
            public float SwingDuration;
            public bool Swinging;
        }

        private Foot left;
        private Foot right;
        private float strideAccum;
        private bool nextIsLeft = true;
        private int stepIndex;
        private bool stepped;

        /// <summary>
        /// Whether the feet are currently hung from the body rather than planted in the world. A
        /// latch, and it has to be one: once <see cref="Hang"/> has moved the feet under the body
        /// they sit at exactly the offset the airborne test measures, so a test re-evaluated from
        /// scratch each frame would come back "grounded" the frame after it fired.
        ///
        /// It is also what makes the landing edge visible. Nothing else in the planner can see it:
        /// <see cref="Tick"/> re-probes a foot only through <see cref="BeginStep"/>, and
        /// <see cref="OutOfReach"/> is a reach test with a 0.4540 threshold on this rig, so the
        /// height error a touchdown leaves behind — one frame of touchdown speed, up to 0.092 m at
        /// 60 fps on <c>DebugMover</c>'s jump — never fires it and would stand the character that
        /// far above its own collider until it had walked a full step interval per foot.
        /// </summary>
        private bool hanging;

        /// <summary>The interval the last <see cref="Tick"/> triggered against — the scaled stride
        /// of whichever foot steps next, halved. Kept so <see cref="GaitPhase"/> can read the
        /// accumulator as a fraction without the caller having to guess which side is due.</summary>
        private float stepInterval;

        public Foot Left => left;
        public Foot Right => right;
        public float StrideAccum => strideAccum;
        public int StepIndex => stepIndex;

        /// <summary>
        /// Whether the feet are hanging from the body instead of standing on the world. The
        /// orchestrator needs it for one thing only: while it is true the world foot targets move
        /// with the body every frame, so they must be re-read every frame rather than held on the
        /// pose grid — see <c>ProceduralRig.LateUpdate</c>.
        ///
        /// It is deliberately not <c>!IsGrounded</c>. A one-frame contact dropout does not hang the
        /// feet (see <see cref="Step"/>), and a rig that re-derived its held targets on the raw
        /// grounded flag would spend that frame reading targets nothing had moved.
        /// </summary>
        public bool Hanging => hanging;

        /// <summary>
        /// Where the gait stands inside one stride, in [0,1) — the phase the pelvis bob and the
        /// lateral sway ride. Read it here rather than keeping a second accumulator outside: the
        /// one the pelvis moves to has to be the one the feet actually land on.
        ///
        /// A caller-side copy drifts in two directions at once. Fed the body's horizontal
        /// displacement it misses the yaw term <see cref="StridePhase.StepDistance"/> adds, so
        /// turning on the spot steps the feet round a pelvis whose phase never moves — a frozen
        /// bob and a lateral sway pinned at whatever constant it stopped on. And divided by the
        /// unscaled <see cref="StridePhase.StepInterval"/> it runs at a different cadence from the
        /// footfalls, which trigger on the per-side stride scaled by up to ±25% at wrongness 1, so
        /// the pelvis compresses when no foot is landing — the beat <c>HipsSolver</c>'s bob comment
        /// chose step frequency precisely to avoid.
        ///
        /// <see cref="StridePhase.StepsPerStride"/> footfalls make one stride, so each footfall is
        /// half a turn and the fraction of the current interval fills in between. Continuous across
        /// a footfall: <see cref="StridePhase.Advance"/> wraps the accumulator to its sub-interval
        /// remainder in the same frame <see cref="stepIndex"/> increments.
        /// </summary>
        public float GaitPhase
        {
            get
            {
                float fraction = stepInterval > 0f ? Mathf.Clamp01(strideAccum / stepInterval) : 0f;
                return Mathf.Repeat((stepIndex + fraction) / StridePhase.StepsPerStride, 1f);
            }
        }

        /// <summary>
        /// Whether the last <see cref="Tick"/> started a swing. The step trigger is distance-driven
        /// and lands in an arbitrary frame, so <see cref="PoseClock"/> has to be told about it —
        /// design/12: "триггер шага обновляет цель немедленно, вне сетки". The orchestrator reads
        /// this and passes it as <c>force</c> to <c>PoseClock.Tick(time, force)</c>; hold the new
        /// target to the next 12 fps boundary instead and it is already outside
        /// <see cref="RigMetrics.ReachLimit"/> at walking pace, which <c>TwoBoneIk</c> answers by
        /// silently straightening the leg.
        ///
        /// Also set by the two off-gait paths in <see cref="Tick"/> — the stranded-foot re-plant
        /// and the discontinuity reset — and by <see cref="Land"/>, for the same reason: all three
        /// move a world foot target outside the grid.
        ///
        /// Valid only for the frame it was set in — <see cref="Step"/> clears it on entry, whatever
        /// it then does with the feet, so the orchestrator can read it unconditionally rather than
        /// only on the frames the gait ran.
        /// </summary>
        public bool Stepped => stepped;

        /// <summary>
        /// Plants both feet flat under the hips, in the stance a walk would have them in. Called at
        /// startup and whenever the rig comes back from a full-body clip, where the stored planted
        /// positions describe a pose that no longer exists — resuming from them makes the first step
        /// after standing up kick backwards.
        ///
        /// <paramref name="stepInterval"/> is the distance between footfalls, and it is what makes
        /// the stance a gait stance rather than a square one: the foot due next stands under the
        /// hips and the other an interval ahead, so the first trigger finds the due foot exactly one
        /// interval behind. See <see cref="RestStance"/> for what a square start costs.
        /// </summary>
        public void Reset(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, RigMetrics metrics)
        {
            strideAccum = 0f;
            nextIsLeft = true;
            stepIndex = 0;
            stepped = false;
            hanging = false;

            Vector3 leftFoot, rightFoot;
            PlaceStance(hipsGround, facing, up, stepInterval, metrics, out leftFoot, out rightFoot);

            left = new Foot { Position = leftFoot, Normal = up };
            right = new Foot { Position = rightFoot, Normal = up };
        }

        /// <summary>
        /// The two rest ankles for the gait phase the planner is currently in: the foot due to step
        /// next sits <see cref="strideAccum"/> behind the hips, the other one a step interval ahead
        /// of it. That is where an ordinary walk has them at every moment, so a stance placed here
        /// costs no phase and no reach — see <see cref="RestStance"/>.
        /// </summary>
        private void PlaceStance(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, RigMetrics metrics,
            out Vector3 leftFoot, out Vector3 rightFoot)
        {
            float interval = Mathf.Max(stepInterval, 0f);
            float due = -Mathf.Clamp(strideAccum, 0f, interval);
            float other = due + interval;

            RestStance.Feet(
                hipsGround, facing, up, metrics,
                nextIsLeft ? due : other,
                nextIsLeft ? other : due,
                out leftFoot, out rightFoot);
        }

        /// <summary>
        /// One frame of the planner, ground contact included. The only per-frame entry point there
        /// is, on purpose: <see cref="Tick"/>, <see cref="Hang"/> and <see cref="Land"/> are the
        /// three things that can happen to the feet in a frame, and <em>which</em> one happens is
        /// decided by the contact state this class owns — not by an <c>if</c> in the orchestrator,
        /// where it cannot be unit-tested and has already been got wrong twice.
        ///
        /// The three cases, and what each is protecting:
        ///
        /// <list type="bullet">
        /// <item><em>Airborne.</em> <see cref="Hang"/> — the feet ride the body. Leaving the world
        /// targets on the take-off floor is not "no change", it is the whole skeleton left behind
        /// on that floor; <see cref="RestStance"/> carries the arithmetic of why.</item>
        /// <item><em>Touchdown.</em> <see cref="Land"/> — both feet are re-probed onto the surface
        /// the character actually came down on. The last airborne frame hung them off a body still
        /// a frame above the floor, and nothing else in this class would ever correct that: only
        /// <see cref="BeginStep"/> re-probes, and <see cref="OutOfReach"/> does not fire for an
        /// error of that size.</item>
        /// <item><em>Grounded.</em> <see cref="Tick"/>, the ordinary gait.</item>
        /// </list>
        ///
        /// <paramref name="contactGrace"/> is the hysteresis between the first two, in metres —
        /// see the parameter doc. <paramref name="grounded"/> is the raw flag off the mover, which
        /// is not the same question as "are the feet in the air".
        /// </summary>
        /// <param name="contactGrace">How far the body's ground plane may drift from the plane the
        /// feet are planted on, while <paramref name="grounded"/> is false, before the plant is
        /// given up and the feet are hung from the body.
        ///
        /// <c>CharacterController.isGrounded</c> drops for a single frame at step edges and slope
        /// crests — <c>DebugMover.groundStickFactor</c>'s own comment names both — and hanging on
        /// that frame teleports a stance foot that legitimately trails the hips by up to
        /// <c>StridePhase.StepInterval</c> (0.1817 m on this rig) to the rest stance directly under
        /// them, plus overwrites any swing mid-arc. Walking a flight of stairs would snap both feet
        /// under the pelvis at every edge.
        ///
        /// A distance and not a number of frames, because a flicker is one frame at whatever rate
        /// the monitor runs at, and not a wall-clock grace either: a grace long enough to cover two
        /// frames at 30 fps is 0.5 m of a real jump at this rig's 5.517 m/s take-off, i.e. it would
        /// swallow the jump it exists to distinguish from the flicker. Measured against the plant,
        /// the two separate cleanly — a flicker moves the body by millimetres, and one 60 fps frame
        /// of take-off already moves it 0.092 m.</param>
        public void Step(
            float deltaTime,
            bool grounded,
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 up,
            float horizontalDisplacement,
            float yawRate,
            float strideLength,
            float arcHeight,
            float swingDuty,
            float swingCeiling,
            float maxSlopeDegrees,
            float probeHeightFactor,
            float maxDropFactor,
            float hipsDescentFactor,
            float contactGrace,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            stepped = false;

            // The interval the stance is laid out against: the stride of whichever foot steps next,
            // halved, exactly as the trigger reads it.
            float restInterval = StridePhase.StepInterval(
                SteppingStride(strideLength, wrongness, nextIsLeft));

            if (!grounded)
            {
                if (!hanging && PlantDrift(hipsGround, up, metrics) > Mathf.Max(contactGrace, 0f))
                {
                    hanging = true;
                }

                if (hanging)
                {
                    Hang(hipsGround, facing, up, restInterval, metrics);
                }

                // Inside the grace: hold. Not a Tick — there is nothing under the character to
                // probe — and not a Hang either, so the planted positions survive exactly as they
                // did before the airborne branch existed.
                return;
            }

            bool landed = hanging;
            if (landed)
            {
                Land(hipsGround, facing, up, restInterval, maxSlopeDegrees, probeHeightFactor,
                     maxDropFactor, hipsDescentFactor, metrics, probe);
                hanging = false;
            }

            Tick(
                deltaTime, hipsGround, facing, up, horizontalDisplacement, yawRate,
                strideLength, arcHeight, swingDuty, swingCeiling, maxSlopeDegrees,
                probeHeightFactor, maxDropFactor, hipsDescentFactor, metrics, wrongness, probe);

            // Re-asserted after Tick, which clears the flag on entry. A landing moves both world
            // foot targets, so the pose clock has to sample this frame rather than hold the
            // airborne pose to the next 1/12 s boundary — the same rule the step trigger follows.
            stepped |= landed;
        }

        /// <summary>
        /// Vertical distance from the body's ground plane to the nearer of the two planes the feet
        /// are planted on. Zero while standing, and it grows the moment the body actually leaves.
        ///
        /// The feet are ankles, so <see cref="RigMetrics.AnkleHeight"/> comes back off to get the
        /// plane they stand on. A swinging foot is judged by <see cref="Foot.SwingTo"/> for the
        /// same reason <see cref="OutOfReach"/> does it: its position is mid-arc and says nothing
        /// about where the ground is.
        ///
        /// Nearer of the two, not lower: with one foot up a step and one down, the character has
        /// not left the ground as long as either is still level with it.
        /// </summary>
        private float PlantDrift(Vector3 hipsGround, Vector3 up, RigMetrics metrics)
        {
            float body = Vector3.Dot(hipsGround, up);
            float leftSole = Vector3.Dot(left.Swinging ? left.SwingTo : left.Position, up) - metrics.AnkleHeight;
            float rightSole = Vector3.Dot(right.Swinging ? right.SwingTo : right.Position, up) - metrics.AnkleHeight;
            return Mathf.Min(Mathf.Abs(body - leftSole), Mathf.Abs(body - rightSole));
        }

        /// <summary>
        /// Re-plants both feet on the surface under the body, keeping the gait state. The touchdown
        /// case, and the reason it cannot be left to the gait: the last airborne frame hung the feet
        /// off <c>ILocomotionSource.GroundPoint</c> as it was one frame before the floor — up to
        /// <c>touchdownSpeed / fps</c> above it, 0.092 m at 60 fps on <c>DebugMover</c>'s jump and
        /// 0.184 m at 30 — and that error goes straight into the pelvis, because
        /// <c>HipsHeight.Solve</c> is handed <c>footY - groundY</c> and the caller adds the ground
        /// back on. The character then stands that far above its own collider until each foot has
        /// been re-planted by an ordinary step, i.e. never while standing still.
        ///
        /// Probed rather than snapped flat, so a landing on a slope or a stair tread puts the feet
        /// on the tread rather than on the plane through the capsule's bottom.
        ///
        /// Not a <see cref="Reset"/>: the accumulator, the alternation and the step index survive,
        /// so the first step after landing carries on from the last one before take-off.
        /// </summary>
        private void Land(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, float maxSlopeDegrees,
            float probeHeightFactor, float maxDropFactor, float hipsDescentFactor,
            RigMetrics metrics, FootTarget.GroundProbe probe)
        {
            Vector3 leftRest, rightRest;
            PlaceStance(hipsGround, facing, up, stepInterval, metrics, out leftRest, out rightRest);

            // RestStance hands back ankles and FootTarget.Resolve wants the spot on the floor, so
            // the ankle lift comes off here and Resolve puts it back along the surface normal.
            Vector3 lift = up * metrics.AnkleHeight;
            float probeHeight = metrics.Scaled(Mathf.Max(probeHeightFactor, 0f));

            float budget = StepDownBudget(metrics, maxDropFactor, hipsDescentFactor);

            Plant(ref left, leftRest - lift, hipsGround, up, probeHeight, budget, maxSlopeDegrees, metrics, probe);
            Plant(ref right, rightRest - lift, hipsGround, up, probeHeight, budget, maxSlopeDegrees, metrics, probe);
        }

        private static void Plant(
            ref Foot foot, Vector3 desired, Vector3 hipsGround, Vector3 up, float probeHeight,
            float maxDrop, float maxSlopeDegrees, RigMetrics metrics, FootTarget.GroundProbe probe)
        {
            Vector3 target, normal;
            int attempts;
            if (!FootTarget.Resolve(
                    desired, hipsGround, up, probeHeight, maxDrop, maxSlopeDegrees,
                    metrics.AnkleHeight, probe, out target, out normal, out attempts))
            {
                // Resolve's own miss exit collapses to the centre line under the body, which is the
                // right answer for a swing target at a ledge — mince rather than step into air —
                // and the wrong one for a stance, where it would stack both ankles on one spot.
                // Keep the stance width and take the body's own plane instead.
                target = desired + up * metrics.AnkleHeight;
                normal = up;
            }

            foot.Position = target;
            foot.Normal = normal;
            foot.Swinging = false;
        }

        /// <summary>
        /// Hangs both feet in the rest stance under the body, leaving the gait state alone.
        ///
        /// The airborne case. <see cref="Tick"/> cannot run up there — a foot has nothing to be
        /// planted on — but the world targets the last grounded frame left behind are what the
        /// pelvis is hung off, and holding them pins the whole skeleton to the take-off floor for
        /// the length of the flight. <see cref="RestStance"/> carries the arithmetic of that
        /// cancellation; it is exact, so nothing that inspects the pelvis <em>offset</em> can see it.
        ///
        /// Deliberately not <see cref="Reset"/>, and the difference is what it leaves alone: the
        /// accumulator, the alternation and the step index all survive, so a jump does not re-phase
        /// the walk and the first step after landing carries on from the last one before take-off.
        /// A swing in progress is ended rather than continued — its target is a spot on a floor the
        /// character is no longer standing on.
        ///
        /// This is not the airborne leg shaping. design/12's <c>tuck</c> and <c>reach</c> drive the
        /// legs off the vertical speed and are a separate job; this is the neutral pose that keeps
        /// the mesh on its collider until they land.
        ///
        /// Private, and reached only through <see cref="Step"/>. Called on the raw grounded flag it
        /// destroys a plant on every one-frame contact dropout — see <see cref="Step"/>'s
        /// <c>contactGrace</c> — and leaves the touchdown error behind with nothing to correct it.
        /// </summary>
        private void Hang(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, RigMetrics metrics)
        {
            Vector3 leftFoot, rightFoot;
            PlaceStance(hipsGround, facing, up, stepInterval, metrics, out leftFoot, out rightFoot);

            left.Position = leftFoot;
            left.Normal = up;
            left.Swinging = false;
            right.Position = rightFoot;
            right.Normal = up;
            right.Swinging = false;
        }

        /// <param name="probeHeightFactor">Height the ground probe starts above the desired spot, as
        /// a factor of a rig length — spec 12's <c>probeHeight = 0.5 x LegLength</c>. A factor and
        /// not a constant for the same reason every other length in this system is one: the rig can
        /// be swapped.</param>
        /// <param name="maxDropFactor">Spec 12's <c>maxDrop = maxDropFactor x LegLength</c>. Bounded
        /// here by what the leg can actually span — see <see cref="StepDownBudget"/>; the factor
        /// sets the appetite, the chain sets the limit.</param>
        /// <param name="hipsDescentFactor">The descent limit the hips solver is given
        /// (<c>HipsHeight.Solve</c>'s <c>maxDrop</c>, a factor of a rig length). The planner needs
        /// it because a step down is only reachable to the extent the pelvis can follow the foot
        /// into it; pass the two different numbers and the planner commits to holes the hips refuse
        /// to descend into.</param>
        /// <remarks>
        /// The grounded frame only, and private for the same reason <see cref="Hang"/> is: run
        /// unconditionally it ticks a gait against ground that is not there, and run on the raw
        /// grounded flag it inherits whatever the last airborne frame left behind. <see cref="Step"/>
        /// is the entry point.
        /// </remarks>
        private void Tick(
            float deltaTime,
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 up,
            float horizontalDisplacement,
            float yawRate,
            float strideLength,
            float arcHeight,
            float swingDuty,
            float swingCeiling,
            float maxSlopeDegrees,
            float probeHeightFactor,
            float maxDropFactor,
            float hipsDescentFactor,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            stepped = false;

            // Turning on the spot moves each foot along an arc of radius stanceWidth/2, so it feeds
            // the same accumulator and the character shuffles round instead of pivoting rigidly.
            // StridePhase.StepDistance owns that sum rather than the expression living here,
            // because the swing duration below has to be solved against the very same number: it
            // is the rate the accumulator actually fills at, not the body's linear speed.
            float stepDistance = StridePhase.StepDistance(
                horizontalDisplacement, yawRate, metrics.StanceWidth, deltaTime);

            // The rate is capped at one step interval per frame, which is exactly what
            // StridePhase.Advance is willing to believe: its modulo drops whole intervals beyond
            // the first, so no frame can ever spend more than one. Feed the raw distance through
            // instead and a single displaced frame — a hitch, a teleport, the netcode correction
            // Advance's own comment names — reports a rate of tens of metres per second, which
            // collapses SwingTiming's gap to nothing and hands StartSwing a duration on the 1 ms
            // floor: the foot then crosses its whole arc in one frame and reads as a teleport.
            float nominalInterval = StridePhase.StepInterval(strideLength);
            float rateDistance = nominalInterval > 0f
                ? Mathf.Min(stepDistance, nominalInterval)
                : stepDistance;
            float distanceRate = deltaTime > 1e-6f ? rateDistance / deltaTime : 0f;

            // A foot is only ever re-planted by the strictly-alternating trigger, so nothing in the
            // gait notices a foot that has stopped being reachable without the body having walked
            // there: a respawn, a teleport, the replicated position snapping on a netcode
            // correction, the CharacterController taking a whole step tread in one Move, or simply
            // the first stride out of a square stance, where the second foot waits two intervals for
            // its turn and spends the last of them a full stride behind the hips. Advance fires at
            // most one step per frame, so the far foot would stay stranded at the old location until
            // another interval of travel accumulated — forever if the character then stands still —
            // with TwoBoneIk straightening that leg across the whole displacement and nothing logged.
            Vector3 stance = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);
            Vector3 leftHip = hipsGround - stance;
            Vector3 rightHip = hipsGround + stance;

            // The same horizontal budget HipsSolver reserves the envelope for: the longer side's
            // step interval with the pelvis sway folded in. It has to be the same number, because
            // the joint height predicted below is the one that solver will produce — guess low here
            // and the test re-plants during ordinary gait, guess high and it never fires.
            float designedForeAft = StridePhase.StepInterval(
                strideLength * Mathf.Max(
                    Mathf.Max(wrongness.LeftStrideScale, wrongness.RightStrideScale), 0f));
            float designedSway = metrics.Scaled(Mathf.Abs(wrongness.LateralSwayFactor));
            float designedHorizontal = Mathf.Sqrt(
                designedForeAft * designedForeAft + designedSway * designedSway);
            float lowestJoint = LowestJointHeight(
                left, leftHip, right, rightHip, up, designedHorizontal,
                metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f)), metrics);

            bool leftStranded = OutOfReach(left, leftHip, up, metrics, lowestJoint);
            bool rightStranded = OutOfReach(right, rightHip, up, metrics, lowestJoint);

            if (leftStranded && rightStranded)
            {
                // Both at once is not a gait failure, it is a discontinuity: the body is somewhere
                // the feet never walked to. Plant both under it rather than swinging them across
                // the gap, and drop this frame's displacement on the floor — it is the jump itself,
                // and spending it would fire a step out of the freshly planted stance.
                Reset(
                    hipsGround, facing, up,
                    StridePhase.StepInterval(SteppingStride(strideLength, wrongness, true)),
                    metrics);
                stepped = true;
                return;
            }

            if (leftStranded || rightStranded)
            {
                // One foot only: re-plant it out of turn. BeginStep leaves the other foot next, so
                // the alternation resumes from the corrected stance.
                BeginStep(leftStranded, hipsGround, facing, up, strideLength, distanceRate, arcHeight,
                          swingDuty, swingCeiling, maxSlopeDegrees, probeHeightFactor, maxDropFactor,
                          hipsDescentFactor, metrics, wrongness, probe);
                stepped = true;
            }

            // The trigger distance comes from the same scaled stride the placement does. Scale only
            // the placement — as this file did — and the two disagree: a foot planted at
            // +S*scale/2 still holds for one unscaled stride of travel and lifts at S*scale/2 - S,
            // so at LeftStrideScale 0.75 the left foot ends up 0.625 strides behind the hips
            // against a reach budget of half a stride, i.e. outside RigMetrics.ReachLimit with
            // TwoBoneIk quietly straightening. Scaled here as well, the excursion runs from
            // +S*sL/2 to -S*sR/2 and its peak is StepInterval(strideLength * max(sL, sR)) — which
            // is the offset the hips height has to be solved for.
            float steppingStride = SteppingStride(strideLength, wrongness, nextIsLeft);
            stepInterval = StridePhase.StepInterval(steppingStride);

            bool step;
            float advanced = StridePhase.Advance(strideAccum, stepDistance, stepInterval, out step);

            // Only the foot that is about to step matters. Refuse on either foot — as this did —
            // and any swingDuty above 1 defers every trigger until the other foot lands, which
            // stretches the cadence to duty*gap, leaves each stance foot planted for duty strides
            // of body travel (0.327 m behind the hips at duty 1.4, against a 0.1817 m budget), and
            // makes the flight phase unreachable at every setting. SwingTiming.MaxDuty is
            // GapsPerSwing * GapSafety = 1.96 precisely so both feet can be off the ground at once
            // — spec 12: "выше порога бега обе ноги могут быть в воздухе одновременно".
            if (step && (nextIsLeft ? left.Swinging : right.Swinging))
            {
                // Should not happen: SwingTiming.Duration bounds the swing by this foot's own next
                // trigger, which is two gaps away. If it ever does, keep the distance banked rather
                // than spending it on a step that cannot be taken.
                strideAccum = Mathf.Min(advanced + stepInterval, stepInterval * 2f);
                step = false;
            }
            else
            {
                strideAccum = advanced;
            }

            if (step)
            {
                BeginStep(nextIsLeft, hipsGround, facing, up, strideLength, distanceRate, arcHeight,
                          swingDuty, swingCeiling, maxSlopeDegrees, probeHeightFactor, maxDropFactor,
                          hipsDescentFactor, metrics, wrongness, probe);
                stepped = true;
            }

            AdvanceSwing(ref left, deltaTime, arcHeight * wrongness.LeftArcScale);
            AdvanceSwing(ref right, deltaTime, arcHeight * wrongness.RightArcScale);
        }

        private void BeginStep(
            bool forLeft, Vector3 hipsGround, Vector3 facing, Vector3 up, float strideLength,
            float distanceRate, float arcHeight, float swingDuty, float swingCeiling,
            float maxSlopeDegrees, float probeHeightFactor, float maxDropFactor,
            float hipsDescentFactor, RigMetrics metrics, WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            float sideSign = forLeft ? -1f : 1f;
            // One number for this step: the placement below and the trigger interval in Tick both
            // read it, so the plant offset and the distance the foot then holds for stay in step.
            float stride = SteppingStride(strideLength, wrongness, forLeft);
            float plantAhead = StridePhase.StepInterval(stride);
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f * sideSign);
            Vector3 desired = hipsGround + facing.normalized * plantAhead + side;

            Vector3 target, normal;
            int attempts;
            FootTarget.Resolve(
                desired, hipsGround, up,
                metrics.Scaled(Mathf.Max(probeHeightFactor, 0f)),
                StepDownBudget(metrics, maxDropFactor, hipsDescentFactor),
                maxSlopeDegrees, metrics.AnkleHeight,
                probe, out target, out normal, out attempts);

            // Solved against the mean of the two feet's intervals, not this foot's own. The budget
            // SwingTiming spends is GapsPerSwing gaps — the other foot's step plus this one's — and
            // with the two scaled differently that sum is 2 * mean, so the mean is the number that
            // makes the bound exact. Pass the long foot's own interval and its swing may outlast
            // its next trigger at the top of the duty range.
            float interval = StridePhase.StepInterval(MeanStride(strideLength, wrongness));
            // Jitter is not applied on top of the duration — SwingTiming.Duration reserves its room
            // inside the gap budget and returns the jittered number, because a multiplier applied
            // afterwards would breach both the budget and the ceiling.
            float duration = SwingTiming.Duration(
                interval, distanceRate, swingDuty, swingCeiling, wrongness.TimingJitter, stepIndex);

            if (forLeft)
            {
                StartSwing(ref left, target, normal, duration);
            }
            else
            {
                StartSwing(ref right, target, normal, duration);
            }

            nextIsLeft = !forLeft;
            stepIndex++;
        }

        /// <summary>
        /// The stride one particular foot steps at: the tuned stride skewed by that side's
        /// WrongnessProfile scale. Both the placement and the trigger interval go through here so
        /// they cannot drift apart.
        /// </summary>
        private static float SteppingStride(float strideLength, WrongnessProfile wrongness, bool forLeft)
        {
            float scale = forLeft ? wrongness.LeftStrideScale : wrongness.RightStrideScale;
            return strideLength * Mathf.Max(scale, 0f);
        }

        /// <summary>Mean of the two feet's strides — one full gait cycle is exactly twice this.</summary>
        private static float MeanStride(float strideLength, WrongnessProfile wrongness)
        {
            return 0.5f * (SteppingStride(strideLength, wrongness, true)
                           + SteppingStride(strideLength, wrongness, false));
        }

        /// <summary>
        /// Deepest a step down may be committed to, below the ground plane under the body.
        ///
        /// This is a reach bound, not a leg-length one. <see cref="FootTarget.Resolve"/> retries on
        /// a miss or on too steep a surface, never on "too far to reach", and its pull-back shortens
        /// the horizontal distance rather than the vertical — so whatever is passed as its
        /// <c>maxDrop</c> is accepted and stepped onto. <c>metrics.Scaled(1f)</c>, i.e.
        /// <see cref="RigMetrics.LegLength"/>, is the one quantity that struct singles out as
        /// neither the bone chain nor what IK can span: it is 0.5191 against a
        /// <see cref="RigMetrics.ReachLimit"/> of 0.4540, of which the flat-ground pose is already
        /// spending 0.4161 vertically.
        ///
        /// Exactly one thing pays for a drop: the pelvis descending after the foot, which
        /// <c>HipsHeight.Solve</c> does one-for-one with the lower foot up to its own limit. The
        /// serialized factor may ask for less but never for more.
        ///
        /// The leg's own headroom at the plant offset, <c>ReachLimit - span</c>, looks like spare
        /// capacity to add on top and is not: <c>span</c> is <see cref="RigMetrics.ReachSpan"/>, the
        /// most vertical the chain has AT that horizontal offset, and the flat pose already stands
        /// on all of it — <see cref="RigMetrics.HipsHeightForReach"/> is defined as exactly that
        /// height. Counting it twice gave <c>(ReachLimit - span) + Scaled(0.4) = 0.2456</c> here,
        /// and a foot committed to the full 0.2456 sits 0.4890 from its joint against a ReachLimit
        /// of 0.4540 — 7.7% over, the foot 2.6 cm off target with the knee clamped straight.
        ///
        /// The arithmetic that makes the answer exact: with the foot <c>d</c> below the plane the
        /// pelvis descends <c>min(d, maxDrop)</c>, so the chain is asked for
        /// <c>span - min(d, maxDrop) + d</c> vertically — equal to <c>span</c> while
        /// <c>d &lt;= maxDrop</c> and over it by the difference beyond. Independent of
        /// <c>plantAhead</c>, which is why it is no longer a parameter: the horizontal offset moves
        /// both the flat pose and the dropped one by the same amount and cancels.
        /// </summary>
        private static float StepDownBudget(
            RigMetrics metrics, float maxDropFactor, float hipsDescentFactor)
        {
            return Mathf.Clamp(
                metrics.Scaled(maxDropFactor),
                0f,
                metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f)));
        }

        /// <summary>
        /// Whether a foot's world target has stopped being reachable from the body's current
        /// position — the test the gait never makes on its own, because the alternating trigger
        /// re-plants on distance travelled and a discontinuity travels no distance.
        ///
        /// The test is against the segment the joint can occupy, from
        /// <paramref name="lowestJointHeight"/> up to <see cref="RigMetrics.IkRootHeight"/> — the
        /// rest pose, and the highest the pelvis ever stands. A target further than the whole
        /// <see cref="RigMetrics.LegChain"/> from every point of that segment cannot be reached at
        /// any hips height in between.
        ///
        /// The floor is the half that was wrong, and it was wrong in one direction only. Clamping
        /// it to zero measures from the ground plane under the hip, where the joint can never be —
        /// <c>HipsHeight.Solve</c> floors it a whole <see cref="RigMetrics.ReachSpan"/> higher — so
        /// anything <em>below</em> the body was judged by its horizontal distance alone and never
        /// re-planted. Two cases on the bench, both silent: the CharacterController stepping up,
        /// where the capsule takes the whole 0.35 m of <c>Step_0.35m</c> in one Move while both feet
        /// stay on the floor below (measured from the plane that reads as 0.3418, inside a limit of
        /// 0.4540), and the first stride out of <see cref="Reset"/> or <see cref="Land"/>, where the
        /// stance is square and the second foot waits two whole intervals for its first trigger —
        /// 0.3634 m behind the hips, which is 0.5524 from the joint against the same limit.
        ///
        /// <c>LegChain</c> and not <c>ReachLimit</c> as the threshold. This is the emergency exit
        /// from the gait, not part of it, and the two are 0.0093 m apart on this rig: the ordinary
        /// stride is solved to sit exactly on ReachLimit at both ends of its excursion, and a step
        /// down committed to the full <see cref="StepDownBudget"/> lands exactly there too, so a
        /// test at ReachLimit is a coin toss on float noise at the two poses the gait visits most.
        /// Past the raw chain there is no pose at all, which is the claim worth acting on.
        ///
        /// A swinging foot is judged by <see cref="Foot.SwingTo"/>: its position is mid-arc and
        /// says nothing, while its destination is the commitment that may have gone stale.
        /// </summary>
        /// <param name="lowestJointHeight">Height above the body's ground plane below which the
        /// <c>UpperLeg</c> joint cannot go — see <see cref="LowestJointHeight"/>.</param>
        private static bool OutOfReach(
            in Foot foot, Vector3 hip, Vector3 up, RigMetrics metrics, float lowestJointHeight)
        {
            Vector3 anchor = foot.Swinging ? foot.SwingTo : foot.Position;
            float low = Mathf.Min(lowestJointHeight, metrics.IkRootHeight);
            float along = Mathf.Clamp(Vector3.Dot(anchor - hip, up), low, metrics.IkRootHeight);
            Vector3 nearest = hip + up * along;
            return (anchor - nearest).sqrMagnitude > metrics.LegChain * metrics.LegChain;
        }

        /// <summary>
        /// The lowest the <c>UpperLeg</c> joint can sit above the body's ground plane, which is what
        /// <see cref="OutOfReach"/> has to measure a stale foot from.
        ///
        /// Two bounds, and the binding one is whichever is higher, because they answer different
        /// questions:
        ///
        /// <list type="bullet">
        /// <item>The <em>feet</em> bound, which is <c>HipsHeight.Solve</c> run on the two ceilings
        /// and not merely the lower of them: the pelvis hangs off the lower ceiling but refuses to
        /// descend more than <paramref name="maxDrop"/> below the higher, and both halves show up
        /// here. On flat ground it is 0.4766, not 0 — miss it entirely and a foot square under the
        /// body but a full stride behind it reads as 0.4189 away instead of 0.5524. Miss only the
        /// descent limit and the same foot, one stride into a 20 degree climb, reads as 0.4622
        /// against a 0.4633 threshold while the pelvis the solver actually produces leaves it at
        /// 0.4704: 0.0164 outside ReachLimit, and never re-planted.</item>
        /// <item>The <em>body</em> bound. The pelvis hangs off the capsule and refuses to descend
        /// more than <paramref name="maxDrop"/> below its own rest height whatever the feet claim —
        /// that refusal is the whole point of <c>HipsHeight.Solve</c>'s limit. Miss this and feet
        /// left behind by a body that has moved up drag the predicted joint down with them, and the
        /// test concludes they are reachable because it has already assumed the pelvis went to
        /// them.</item>
        /// </list>
        ///
        /// Each foot's own horizontal offset is what its span is measured at, and never less than
        /// the designed one: the offset sweeps the whole step interval while the foot is planted, so
        /// a ceiling read at mid-stance would be an over-estimate by the time the foot reaches the
        /// back of its stroke. Same rule, same reason, as <c>HipsSolver.RestHeightFor</c> — and it
        /// has to be the same rule, or this predicts a pelvis the solver does not produce.
        /// </summary>
        private static float LowestJointHeight(
            in Foot left, Vector3 leftHip, in Foot right, Vector3 rightHip, Vector3 up,
            float designedHorizontal, float maxDrop, RigMetrics metrics)
        {
            float bodyBound =
                metrics.AnkleHeight + metrics.ReachSpan(designedHorizontal) - Mathf.Max(maxDrop, 0f);

            // Through HipsHeight.Solve itself rather than an inlined min/max, so this prediction
            // cannot drift away from the pelvis it is predicting. The ceilings are already joint
            // heights, hence the zero rest heights.
            float feetBound = HipsHeight.Solve(
                CeilingFor(left, leftHip, up, designedHorizontal, metrics), 0f,
                CeilingFor(right, rightHip, up, designedHorizontal, metrics), 0f,
                Mathf.Max(maxDrop, 0f));

            return Mathf.Max(bodyBound, feetBound);
        }

        /// <summary>
        /// The joint height this one foot allows: its own height plus the vertical span the chain
        /// has left at its own horizontal offset.
        ///
        /// Measured from that leg's own hip and not from the body's centre line, so the half stance
        /// width both the joint and the foot target carry cancels instead of being charged as
        /// horizontal reach — 0.182 m of it on this rig, which would swallow the whole stride budget
        /// and predict a pelvis far below the one the solver produces.
        /// </summary>
        private static float CeilingFor(
            in Foot foot, Vector3 hip, Vector3 up, float designedHorizontal, RigMetrics metrics)
        {
            Vector3 anchor = foot.Swinging ? foot.SwingTo : foot.Position;
            Vector3 offset = anchor - hip;
            float vertical = Vector3.Dot(offset, up);
            float horizontal = (offset - up * vertical).magnitude;
            return vertical + metrics.ReachSpan(Mathf.Max(horizontal, designedHorizontal));
        }

        private static void StartSwing(ref Foot foot, Vector3 target, Vector3 normal, float duration)
        {
            foot.SwingFrom = foot.Position;
            foot.SwingFromNormal = foot.Normal;
            foot.SwingTo = target;
            foot.SwingToNormal = normal;
            foot.SwingProgress = 0f;
            foot.SwingDuration = Mathf.Max(duration, 1e-3f);
            foot.Swinging = true;
        }

        private static void AdvanceSwing(ref Foot foot, float deltaTime, float arcHeight)
        {
            if (!foot.Swinging)
            {
                return;
            }

            foot.SwingProgress = Mathf.Clamp01(foot.SwingProgress + deltaTime / foot.SwingDuration);

            // The lift axis is the surface the foot is travelling between, not world up. On a 50
            // degree ramp — the slope limit the planner itself passes to FootTarget — a world-up
            // lift gives only cos(50) = 64% of the arc as clearance perpendicular to the ground,
            // so the toe ploughs along the slope instead of clearing it.
            Vector3 liftAxis = Vector3.Slerp(foot.SwingFromNormal, foot.SwingToNormal, foot.SwingProgress);

            foot.Position = StepArc.Sample(foot.SwingFrom, foot.SwingTo, arcHeight, liftAxis, foot.SwingProgress);
            foot.Normal = liftAxis;

            if (foot.SwingProgress >= 1f)
            {
                foot.Swinging = false;
                foot.Position = foot.SwingTo;
                foot.Normal = foot.SwingToNormal;
            }
        }
    }
}
