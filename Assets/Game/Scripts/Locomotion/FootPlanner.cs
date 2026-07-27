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

        public Foot Left => left;
        public Foot Right => right;
        public float StrideAccum => strideAccum;
        public int StepIndex => stepIndex;

        /// <summary>
        /// Whether the last <see cref="Tick"/> started a swing. The step trigger is distance-driven
        /// and lands in an arbitrary frame, so <see cref="PoseClock"/> has to be told about it —
        /// design/12: "триггер шага обновляет цель немедленно, вне сетки". The orchestrator reads
        /// this and passes it as <c>force</c> to <c>PoseClock.Tick(time, force)</c>; hold the new
        /// target to the next 12 fps boundary instead and it is already outside
        /// <see cref="RigMetrics.ReachLimit"/> at walking pace, which <c>TwoBoneIk</c> answers by
        /// silently straightening the leg.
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
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);
            left = new Foot { Position = hipsGround - side + up * metrics.AnkleHeight, Normal = up };
            right = new Foot { Position = hipsGround + side + up * metrics.AnkleHeight, Normal = up };
            strideAccum = 0f;
            nextIsLeft = true;
            stepIndex = 0;
            stepped = false;
        }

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
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            stepped = false;
            float stepInterval = StridePhase.StepInterval(strideLength);

            // Turning on the spot moves each foot along an arc of radius stanceWidth/2, so it feeds
            // the same accumulator and the character shuffles round instead of pivoting rigidly.
            // StridePhase.StepDistance owns that sum rather than the expression living here,
            // because the swing duration below has to be solved against the very same number: it
            // is the rate the accumulator actually fills at, not the body's linear speed.
            float stepDistance = StridePhase.StepDistance(
                horizontalDisplacement, yawRate, metrics.StanceWidth, deltaTime);
            float distanceRate = deltaTime > 1e-6f ? stepDistance / deltaTime : 0f;

            bool step;
            float advanced = StridePhase.Advance(strideAccum, stepDistance, stepInterval, out step);

            if (step && (left.Swinging || right.Swinging))
            {
                // Should not happen once SwingTiming.Duration is used, since the swing is a
                // fraction of the gap between triggers. If it ever does, keep the distance banked
                // rather than spending it on a step that cannot be taken.
                strideAccum = Mathf.Min(advanced + stepInterval, stepInterval * 2f);
                step = false;
            }
            else
            {
                strideAccum = advanced;
            }

            if (step)
            {
                BeginStep(hipsGround, facing, up, strideLength, distanceRate, arcHeight,
                          swingDuty, swingCeiling, maxSlopeDegrees, metrics, wrongness, probe);
                stepped = true;
            }

            AdvanceSwing(ref left, deltaTime, arcHeight * wrongness.LeftArcScale);
            AdvanceSwing(ref right, deltaTime, arcHeight * wrongness.RightArcScale);
        }

        private void BeginStep(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float strideLength, float distanceRate,
            float arcHeight, float swingDuty, float swingCeiling, float maxSlopeDegrees,
            RigMetrics metrics, WrongnessProfile wrongness, FootTarget.GroundProbe probe)
        {
            float sideSign = nextIsLeft ? -1f : 1f;
            float strideScale = nextIsLeft ? wrongness.LeftStrideScale : wrongness.RightStrideScale;
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f * sideSign);
            Vector3 desired = hipsGround + facing.normalized * (strideLength * 0.5f * strideScale) + side;

            Vector3 target, normal;
            int attempts;
            FootTarget.Resolve(
                desired, hipsGround, up,
                metrics.Scaled(0.5f), metrics.Scaled(1f), maxSlopeDegrees, metrics.AnkleHeight,
                probe, out target, out normal, out attempts);

            float interval = StridePhase.StepInterval(strideLength);
            // Jitter is not applied on top of the duration — SwingTiming.Duration reserves its room
            // inside the gap budget and returns the jittered number, because a multiplier applied
            // afterwards would breach both the budget and the ceiling.
            float duration = SwingTiming.Duration(
                interval, distanceRate, swingDuty, swingCeiling, wrongness.TimingJitter, stepIndex);

            if (nextIsLeft)
            {
                StartSwing(ref left, target, normal, duration);
            }
            else
            {
                StartSwing(ref right, target, normal, duration);
            }

            nextIsLeft = !nextIsLeft;
            stepIndex++;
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
