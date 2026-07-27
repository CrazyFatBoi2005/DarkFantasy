using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Step timing. The accumulator is fed distance, never time — that is what removes the
    /// blend tree: walk slowly and steps are rare, sprint and they are frequent, slide on ice
    /// and the feet do not cycle at all because no distance was covered.
    /// </summary>
    public static class StridePhase
    {
        /// <summary>
        /// Adds <paramref name="displacement"/> to the accumulator and reports whether a step
        /// falls due. The remainder is carried, not dropped, so fast movement stays in phase.
        /// </summary>
        public static float Advance(float accum, float displacement, float strideLength, out bool step)
        {
            step = false;
            if (strideLength <= 0f)
            {
                return accum;
            }

            accum += Mathf.Abs(displacement);
            if (accum >= strideLength)
            {
                accum -= strideLength;
                step = true;
            }

            return accum;
        }
    }
}
