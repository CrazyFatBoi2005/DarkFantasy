using System;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Pure wheel kinematics. The rotation is a function of elapsed server time only, so every client lands on
    /// the server-chosen sector at the same moment whatever its frame rate, and a late client simply evaluates a
    /// later time.
    /// </summary>
    public static class WheelMath
    {
        /// <summary>Total clockwise rotation that parks the angle <paramref name="targetDegrees"/> under the pointer.</summary>
        public static double FinalRotation(double targetDegrees, int fullTurns)
        {
            double t = targetDegrees % 360.0; if (t < 0) t += 360.0;
            return 360.0 * Math.Max(0, fullTurns) + (360.0 - t) % 360.0;
        }

        /// <summary>
        /// Speed rises linearly for <paramref name="accelFraction"/> of the spin, then falls as a square so the
        /// wheel eases to a stop exactly at the target. <paramref name="normalized"/> is clamped to [0,1].
        /// </summary>
        public static double RotationAt(double normalized, double finalRotation, double accelFraction = .25)
        {
            double t = Math.Min(1.0, Math.Max(0.0, normalized));
            double a = Math.Min(.9, Math.Max(.05, accelFraction));
            double peak = finalRotation / (a / 2.0 + (1.0 - a) / 3.0);
            if (t <= a) return peak * t * t / (2.0 * a);
            double s = (t - a) / (1.0 - a), rest = 1.0 - s;
            return peak * a / 2.0 + peak * (1.0 - a) * (1.0 - rest * rest * rest) / 3.0;
        }

        /// <summary>Moves a spark clockwise over a stationary ring to the center of the chosen weight unit.</summary>
        public static double SparkAngle(double now, double start, double duration,
            int winningUnit, int totalWeight, int fullTurns, double acceleration, bool reducedMotion)
        {
            if (now < start) return 0d;
            double progress = Normalized(now, start, duration);
            double target = 360d * (winningUnit + .5d) / Math.Max(1, totalWeight);
            // Reduced motion should not disclose the selected sector before the scheduled reveal.
            if (reducedMotion) return progress < 1d ? 0d : target;
            return RotationAt(progress, 360d * Math.Max(0, fullTurns) + target, acceleration);
        }

        public static double Normalized(double serverNow, double start, double spinSeconds)
            => spinSeconds <= 0.0 ? 1.0 : Math.Min(1.0, Math.Max(0.0, (serverNow - start) / spinSeconds));
    }
}
