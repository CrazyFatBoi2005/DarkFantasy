using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Step timing. The accumulator is fed distance, never time — that is what removes the
    /// blend tree: walk slowly and steps are rare, sprint and they are frequent, slide on ice
    /// and the feet do not cycle at all because no distance was covered.
    ///
    /// A <em>stride</em> and a <em>step</em> are not the same distance and mixing them up
    /// breaks the leg geometry rather than just the naming. The planner plants a foot half a
    /// stride ahead of the hips (spec 12, "Куда ставится нога"), so for the foot to come back
    /// to half a stride <em>behind</em> the hips by the time it lifts — which is what the reach
    /// budget in <see cref="RigMetrics.HipsHeightForReach"/> is solved for — it must stay
    /// planted for exactly one stride of body travel. Two feet alternating means a step falls
    /// due every half stride: see <see cref="StepInterval"/>.
    /// </summary>
    public static class StridePhase
    {
        /// <summary>
        /// Steps in one stride. A stride is the full cycle, the same foot planting twice; a
        /// step is one foot planting. Two feet, so two steps — this is the ordinary gait
        /// definition and not a tunable.
        /// </summary>
        public const int StepsPerStride = 2;

        /// <summary>
        /// Distance the body covers between consecutive footfalls, which is what
        /// <see cref="Advance"/> wants — never the stride itself.
        ///
        /// Feed <see cref="Advance"/> the stride instead and each individual foot re-plants
        /// only every second stride, so a foot planted at +stride/2 sits at -1.5 strides by
        /// lift-off: 0.545 m of fore-aft excursion on this rig against a reach limit of
        /// 0.454 m. <c>TwoBoneIk</c> answers an out-of-range target by straightening rather
        /// than failing, so the trailing foot would silently come off its world target and
        /// slide through the last third of every stance — exactly the failure the
        /// distance-driven trigger exists to prevent.
        /// </summary>
        public static float StepInterval(float strideLength)
        {
            return strideLength / StepsPerStride;
        }

        /// <summary>
        /// Adds <paramref name="displacement"/> to the accumulator and reports whether a step
        /// falls due. The remainder is carried, not dropped, so fast movement stays in phase.
        ///
        /// <paramref name="stepInterval"/> is the distance between two footfalls, not the
        /// stride — pass <see cref="StepInterval"/> of the stride, never the stride itself.
        /// </summary>
        public static float Advance(float accum, float displacement, float stepInterval, out bool step)
        {
            step = false;
            if (stepInterval <= 0f)
            {
                return accum;
            }

            accum += Mathf.Abs(displacement);
            if (accum >= stepInterval)
            {
                accum -= stepInterval;
                step = true;
            }

            return accum;
        }
    }
}
