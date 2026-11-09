using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Swept horizontal sole envelope for immutable baked rig geometry. Sloping contact planes
    /// keep the uncached path: FootOutput's terrain clearance can then alter horizontal extents too.</summary>
    public struct UHPAObstacleSweepCache
    {
        private quaternion liftoffRotation, landingRotation;
        private float3 direction, correction;
        private UHPAFootPivotOverride pivots;
        private float4 roll;
        private float backward, footLength, liftoffRoll;
        private byte valid;

        public bool Reuse(in UHPAFootGaitState foot, float3 along, float reverse, bool running, in UHPAGaitSettings s)
        {
            bool flat = math.all(foot.Normal == new float3(0, 1, 0))
                && math.all(foot.LiftoffNormal == new float3(0, 1, 0))
                && math.all(foot.LandingNormal == new float3(0, 1, 0));
            var parameters = new float4(running ? s.RunToeDegrees : s.WalkToeDegrees,
                running ? s.RunHeelDegrees : s.WalkHeelDegrees, s.ObstacleToeUpDegrees, s.SwingPeak);
            bool same = flat && valid != 0 && foot.ObstacleLeading > 0f
                && math.all(liftoffRotation.value == foot.LiftoffRotation.value)
                && math.all(landingRotation.value == foot.LandingRotation.value)
                && math.all(direction == along) && math.all(correction == foot.LiftoffAnkleCorrection)
                && liftoffRoll == foot.ObstacleLiftoffRoll
                && math.all(roll == parameters) && backward == reverse && footLength == s.FootLengthHeightFraction
                && pivots.HasValue == foot.Pivots.HasValue
                && math.all(pivots.HeelOffsetInRoot == foot.Pivots.HeelOffsetInRoot)
                && math.all(pivots.ToeOffsetInRoot == foot.Pivots.ToeOffsetInRoot);
            liftoffRotation = foot.LiftoffRotation; landingRotation = foot.LandingRotation;
            direction = along; correction = foot.LiftoffAnkleCorrection; pivots = foot.Pivots;
            roll = parameters; liftoffRoll = foot.ObstacleLiftoffRoll; backward = reverse; footLength = s.FootLengthHeightFraction;
            valid = (byte)(flat ? 1 : 0);
            return same;
        }
    }
}
