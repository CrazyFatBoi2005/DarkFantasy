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

        /// <summary>The interval the last <see cref="Tick"/> triggered against — the scaled stride
        /// of whichever foot steps next, halved. Kept so <see cref="GaitPhase"/> can read the
        /// accumulator as a fraction without the caller having to guess which side is due.</summary>
        private float stepInterval;

        public Foot Left => left;
        public Foot Right => right;
        public float StrideAccum => strideAccum;
        public int StepIndex => stepIndex;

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
        /// and the discontinuity reset — for the same reason: both move a world foot target
        /// outside the grid.
        ///
        /// Valid only for the frame it was set in — <see cref="Tick"/> clears it on entry.
        /// </summary>
        public bool Stepped => stepped;

        /// <summary>
        /// Plants both feet flat under the hips. Called at startup and whenever the rig comes back
        /// from a full-body clip, where the stored planted positions describe a pose that no longer
        /// exists — resuming from them makes the first step after standing up kick backwards.
        /// </summary>
        public void Reset(Vector3 hipsGround, Vector3 facing, Vector3 up, RigMetrics metrics)
        {
            Vector3 leftFoot, rightFoot;
            RestStance.Feet(hipsGround, facing, up, metrics, out leftFoot, out rightFoot);

            left = new Foot { Position = leftFoot, Normal = up };
            right = new Foot { Position = rightFoot, Normal = up };
            strideAccum = 0f;
            nextIsLeft = true;
            stepIndex = 0;
            stepped = false;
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
        /// </summary>
        public void Hang(Vector3 hipsGround, Vector3 facing, Vector3 up, RigMetrics metrics)
        {
            Vector3 leftFoot, rightFoot;
            RestStance.Feet(hipsGround, facing, up, metrics, out leftFoot, out rightFoot);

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
        public void Tick(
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
            // there: a respawn, a teleport, or the replicated position snapping on a netcode
            // correction. Advance fires at most one step per frame, so the far foot would stay
            // stranded at the old location until another interval of travel accumulated — forever
            // if the character then stands still — with TwoBoneIk straightening that leg across the
            // whole displacement and nothing logged.
            Vector3 stance = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);
            bool leftStranded = OutOfReach(left, hipsGround - stance, up, metrics);
            bool rightStranded = OutOfReach(right, hipsGround + stance, up, metrics);

            if (leftStranded && rightStranded)
            {
                // Both at once is not a gait failure, it is a discontinuity: the body is somewhere
                // the feet never walked to. Plant both under it rather than swinging them across
                // the gap, and drop this frame's displacement on the floor — it is the jump itself,
                // and spending it would fire a step out of the freshly planted stance.
                Reset(hipsGround, facing, up, metrics);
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
                StepDownBudget(metrics, plantAhead, maxDropFactor, hipsDescentFactor),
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
        /// Two things pay for a drop. The leg's own headroom, <c>ReachLimit - span</c>, is what is
        /// left of the chain once the stride has taken its horizontal bite — 0.038 m on this rig,
        /// nearly nothing. The rest is bought by the pelvis descending after the foot, which
        /// <c>HipsHeight.Solve</c> does one-for-one with the lower foot up to its own limit. Their
        /// sum is 0.2455 m here, about <c>Scaled(0.47)</c>; the serialized factor may ask for less
        /// but never for more.
        /// </summary>
        private static float StepDownBudget(
            RigMetrics metrics, float plantAhead, float maxDropFactor, float hipsDescentFactor)
        {
            float reach = metrics.ReachLimit;
            float span = Mathf.Sqrt(Mathf.Max(reach * reach - plantAhead * plantAhead, 0f));
            float ceiling = (reach - span) + metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f));
            return Mathf.Clamp(metrics.Scaled(maxDropFactor), 0f, ceiling);
        }

        /// <summary>
        /// Whether a foot's world target has stopped being reachable from the body's current
        /// position — the test the gait never makes on its own, because the alternating trigger
        /// re-plants on distance travelled and a discontinuity travels no distance.
        ///
        /// The hips solver owns the pelvis height, so the exact <c>UpperLeg</c> joint position is
        /// not known here. The test is therefore against the whole segment the joint can occupy:
        /// from the ground plane under that hip up to <see cref="RigMetrics.IkRootHeight"/>, the
        /// rest pose and the highest the pelvis ever stands. A target further than
        /// <see cref="RigMetrics.ReachLimit"/> from every point of that segment is unreachable at
        /// every hips height, which is the only claim the planner can make by itself — and being
        /// the conservative claim, it never fires during ordinary gait, where the excursion is half
        /// a stride (0.18 m) against a limit of 0.454 m.
        ///
        /// A swinging foot is judged by <see cref="Foot.SwingTo"/>: its position is mid-arc and
        /// says nothing, while its destination is the commitment that may have gone stale.
        /// </summary>
        private static bool OutOfReach(in Foot foot, Vector3 hip, Vector3 up, RigMetrics metrics)
        {
            Vector3 anchor = foot.Swinging ? foot.SwingTo : foot.Position;
            float along = Mathf.Clamp(Vector3.Dot(anchor - hip, up), 0f, metrics.IkRootHeight);
            Vector3 nearest = hip + up * along;
            return (anchor - nearest).sqrMagnitude > metrics.ReachLimit * metrics.ReachLimit;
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
