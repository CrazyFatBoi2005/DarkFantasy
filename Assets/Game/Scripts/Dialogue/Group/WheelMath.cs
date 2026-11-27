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
        public const float DefaultAccelerationFraction = .16f;
        private const double BrakeSpeedExponent = 1.6;

        /// <summary>Total clockwise rotation that parks the angle <paramref name="targetDegrees"/> under the pointer.</summary>
        public static double FinalRotation(double targetDegrees, int fullTurns)
        {
            double t = targetDegrees % 360.0; if (t < 0) t += 360.0;
            return 360.0 * Math.Max(0, fullTurns) + (360.0 - t) % 360.0;
        }

        /// <summary>
        /// Speed rises linearly for <paramref name="accelFraction"/> of the spin, then decreases smoothly so the
        /// wheel eases to a stop exactly at the target. <paramref name="normalized"/> is clamped to [0,1].
        /// </summary>
        public static double RotationAt(double normalized, double finalRotation, double accelFraction = DefaultAccelerationFraction)
        {
            double t = Math.Min(1.0, Math.Max(0.0, normalized));
            double a = Math.Min(.9, Math.Max(.05, accelFraction));
            double brakeIntegral = 1.0 / (BrakeSpeedExponent + 1.0);
            double peak = finalRotation / (a / 2.0 + (1.0 - a) * brakeIntegral);
            if (t <= a) return peak * t * t / (2.0 * a);
            double s = (t - a) / (1.0 - a), rest = 1.0 - s;
            return peak * a / 2.0 + peak * (1.0 - a) * brakeIntegral * (1.0 - Math.Pow(rest, BrakeSpeedExponent + 1.0));
        }

        /// <summary>Turns the chosen weight unit to the fixed pointer at the top.</summary>
        public static double DiscRotation(double now, double start, double duration,
            int winningUnit, int totalWeight, int fullTurns, double acceleration, bool reducedMotion)
        {
            if (now < start) return 0d;
            double progress = Normalized(now, start, duration);
            double target = 360d * (winningUnit + .5d) / Math.Max(1, totalWeight);
            // Reduced motion should not disclose the selected sector before the scheduled reveal.
            if (reducedMotion) return progress < 1d ? 0d : FinalRotation(target, 0);
            return RotationAt(progress, FinalRotation(target, fullTurns), acceleration);
        }

        public static double Normalized(double serverNow, double start, double spinSeconds)
            => spinSeconds <= 0.0 ? 1.0 : Math.Min(1.0, Math.Max(0.0, (serverNow - start) / spinSeconds));
    }
}
