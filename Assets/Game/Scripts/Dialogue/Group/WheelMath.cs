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

        public static double Normalized(double serverNow, double start, double spinSeconds)
            => spinSeconds <= 0.0 ? 1.0 : Math.Min(1.0, Math.Max(0.0, (serverNow - start) / spinSeconds));
    }
}
