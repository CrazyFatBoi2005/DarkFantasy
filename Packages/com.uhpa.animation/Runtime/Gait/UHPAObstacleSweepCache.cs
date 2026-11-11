using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Swept horizontal sole envelope for immutable baked rig geometry. Sloping contact planes
    /// keep the uncached path: FootOutput's terrain clearance can then alter horizontal extents too.</summary>
    public struct UHPAObstacleSweepCache
    {
        private quaternion liftoffRotation, landingRotation;
        private float3 direction, correction;
        private float3 heelPivot, toePivot;
        private float4 roll;
        public float2 Standing;
        private float backward, footLength, liftoffRoll, plantar;
        private uint spanHeightAndPivot;

        // Obstacle heights are nonnegative. Their unused sign bit preserves the pivot-presence
        // flag without padding the six-contact gait state; every height magnitude bit is retained.
        private static uint HeightAndPivot(in UHPAFootGaitState foot)
            => (math.asuint(math.abs(foot.Obstacle.Height)) & 0x7FFFFFFFu)
                | (foot.Pivots.HasValue != 0 ? 0x80000000u : 0u);

        public bool Reuse(in UHPAFootGaitState foot, float3 along, float reverse, bool running, in UHPAGaitSettings s)
        {
            bool flat = math.all(foot.Normal == new float3(0, 1, 0))
                && math.all(foot.LiftoffNormal == new float3(0, 1, 0))
                && math.all(foot.LandingNormal == new float3(0, 1, 0));
            var parameters = new float4(running ? s.RunToeDegrees : s.WalkToeDegrees,
                running ? s.RunHeelDegrees : s.WalkHeelDegrees, s.ObstacleToeUpDegrees, s.SwingPeak);
            bool same = flat && plantar == s.AnklePlantarflexionDegrees && foot.ObstacleLeading > 0f
                && math.all(liftoffRotation.value == foot.LiftoffRotation.value)
                && math.all(landingRotation.value == foot.LandingRotation.value)
                && math.all(direction == along) && math.all(correction == foot.LiftoffAnkleCorrection)
                && liftoffRoll == foot.ObstacleLiftoffRoll && spanHeightAndPivot == HeightAndPivot(foot)
                && math.all(roll == parameters) && backward == reverse && footLength == s.FootLengthHeightFraction
                && math.all(heelPivot == foot.Pivots.HeelOffsetInRoot)
                && math.all(toePivot == foot.Pivots.ToeOffsetInRoot);
            liftoffRotation = foot.LiftoffRotation; landingRotation = foot.LandingRotation;
            direction = along; correction = foot.LiftoffAnkleCorrection;
            heelPivot = foot.Pivots.HeelOffsetInRoot; toePivot = foot.Pivots.ToeOffsetInRoot;
            plantar = flat ? s.AnklePlantarflexionDegrees : -s.AnklePlantarflexionDegrees;
            spanHeightAndPivot = HeightAndPivot(foot);
            roll = parameters; liftoffRoll = foot.ObstacleLiftoffRoll; backward = reverse; footLength = s.FootLengthHeightFraction;
            return same;
        }
    }
}
