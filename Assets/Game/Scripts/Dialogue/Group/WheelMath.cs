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
        public const float DefaultAccelerationFraction = .08f;
        public const double WindupSeconds = .27d;
        private const double WindupDegrees = 16d;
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

        public static int RevealedSectors(double serverNow, double firstReveal, double interval, int count)
        {
            int revealed = 0;
            while (revealed < count && serverNow >= firstReveal + interval * revealed)
                revealed++;
            return revealed;
        }

        public static float SectorCuePitch(int index, int count)
        {
            double semitones = Math.Min(2d, 12d / Math.Max(1, count - 1));
            return (float)Math.Pow(2d, index * semitones / 12d);
        }

        /// <summary>Winds back during the final part of the lead-in, then spins forward from that pose.</summary>
        public static double DiscRotation(double now, GroupSnapshot snapshot, int fullTurns, double acceleration, bool reducedMotion)
        {
            double target = 360d * (snapshot.WinningUnit + .5d) / Math.Max(1, snapshot.TotalWeight);
            if (snapshot.WheelSkipped || now >= snapshot.ResultLineStart)
                return FinalRotation(target, 0);
            if (reducedMotion) return 0d;
            if (now < snapshot.WheelStart)
            {
                double t = Normalized(now, snapshot.WheelStart - WindupSeconds, WindupSeconds);
                return -WindupDegrees * t * t * (3d - 2d * t);
            }
            return -WindupDegrees + RotationAt(Normalized(now, snapshot.WheelStart, snapshot.SpinSeconds),
                FinalRotation(target, fullTurns) + WindupDegrees, acceleration);
        }

        /// <summary>The weighted sector under the fixed pointer, or -1 outside forward motion.</summary>
        public static int SpinningSectorIndex(double now, double rotation, GroupSnapshot snapshot, bool reducedMotion)
        {
            if (reducedMotion || snapshot.WheelSkipped || now < snapshot.WheelStart || now >= snapshot.ResultLineStart)
                return -1;

            double angle = (360d - rotation % 360d) % 360d;
            double unit = angle * snapshot.TotalWeight / 360d;
            for (int i = snapshot.Sectors.Length - 1; i >= 0; i--)
                if (unit >= snapshot.Sectors[i].StartUnit)
                    return i;
            return -1;
        }

        public static double Normalized(double serverNow, double start, double spinSeconds)
            => spinSeconds <= 0.0 ? 1.0 : Math.Min(1.0, Math.Max(0.0, (serverNow - start) / spinSeconds));
    }
}
