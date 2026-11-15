using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>A measured landing, tied to the exact target that was queried. No inferred gap plane.</summary>
    public struct UHPATerrainFoothold
    {
        public float3 SampleTarget, Point, Normal;
        public float ClearanceHeight;
        public byte HasSample, Adjusted, Supported, Blocked;
    }

    /// <summary>Pure, blittable foothold rules; host perception supplies all collision evidence.</summary>
    public static class TerrainFoothold
    {
        /// <summary>Keep physical blockers authoritative; missing support uses the same host feedback contract.</summary>
        public static UHPATerrainFeedback Feedback(in UHPATerrainFeedback obstacle, in UHPAGaitInput input)
        {
            if (obstacle.Blocked != 0) return obstacle;
            var support = input.LeftFoothold.Blocked != 0 ? input.LeftFoothold : input.RightFoothold;
            if (support.Blocked == 0) return obstacle;
            return new UHPATerrainFeedback { Blocked = 1, Reason = UHPATerrainBlockedReason.NoSupport,
                Point = support.SampleTarget, Normal = support.Normal, SuggestedAction = UHPATerrainAction.None };
        }

        // Existing sole penetration budget shared by support fitting and span-model validation.
        public const float SoleClearanceFraction = .002f;
        public const int Candidates = 9;
        public const int SamplesPerCandidate = 5;

        /// <summary>Use the foundation's inclusive world-height boundary for either step direction.</summary>
        public static bool WithinStepHeight(float height, float support, float leg, in UHPAGaitSettings settings)
            => !GaitCycle.StepExceedsHeightLimit(math.max(height, support), math.min(height, support), leg, settings);

        public static bool MixedHeights(in UHPASwingProfile profile, float start, float end, float tolerance)
        {
            if (profile.Valid == 0) return false;
            bool up = false, down = false;
            float previous = start;
            for (int k = 0; k <= UHPASwingProfile.Samples; k++)
            {
                float next = k == UHPASwingProfile.Samples ? end : profile.PerceptionHeight(k);
                up |= next - previous > tolerance;
                down |= previous - next > tolerance;
                previous = next;
            }
            return up && down;
        }

        public static bool IsStairProfile(in UHPASwingProfile profile, float start, float end,
            float leg, in UHPAGaitSettings settings)
        {
            float tolerance = .005f * leg;
            if (profile.Valid == 0 || MixedHeights(profile, start, end, tolerance)) return false;
            float previous = start;
            bool levelBefore = true;
            for (int k = 0; k < UHPASwingProfile.Samples - 1; k++)
            {
                float height = profile.PerceptionHeight(k);
                float change = math.abs(height - previous);
                if (levelBefore && change > settings.FootLiftFraction * leg
                    && WithinStepHeight(height, previous, leg, settings)
                    && math.abs(profile.PerceptionHeight(k + 1) - height) <= tolerance) return true;
                levelBefore = change <= tolerance;
                previous = height;
            }
            return false;
        }

        public static float3 Candidate(int index, float3 target, float3 liftoff, float3 travel, float3 right,
            float stride, float hipWidth, float maximumStep, in UHPAGaitSettings settings)
        {
            float offset = settings.FootholdOffsetFraction * stride;
            switch (index)
            {
                case 1: return target - travel * offset;
                case 2: return target + travel * offset;
                case 3: return target - travel * (2f * offset);
                case 4: return target + travel * (2f * offset);
                case 5: return target - right * (settings.FootholdSideOffsetFraction * hipWidth);
                case 6: return target + right * (settings.FootholdSideOffsetFraction * hipWidth);
                case 7: return target + travel * math.max(0f,
                    settings.GapStepExtension * maximumStep - math.dot(target - liftoff, travel));
                case 8: return liftoff;
                default: return target;
            }
        }

        public static float SupportFraction(in UHPAGroundHit centre, in UHPAGroundHit heel,
            in UHPAGroundHit toe, in UHPAGroundHit inner, in UHPAGroundHit outer, float leg,
            in UHPAGaitSettings settings)
        {
            if (centre.Valid == 0 || math.normalizesafe(centre.Normal).y < math.cos(math.radians(settings.FootholdSlopeDegrees))) return 0f;
            float tolerance = settings.FootholdPlaneToleranceFraction * leg;
            return .25f * (OnPlane(centre, heel, tolerance) + OnPlane(centre, toe, tolerance)
                + OnPlane(centre, inner, tolerance) + OnPlane(centre, outer, tolerance));
        }

        private static int OnPlane(in UHPAGroundHit centre, in UHPAGroundHit sample, float tolerance)
            => sample.Valid != 0 && math.abs(math.dot(sample.Point - centre.Point,
                math.normalizesafe(centre.Normal, new float3(0, 1, 0)))) <= tolerance ? 1 : 0;

        public static UHPAGroundHit FitPlane(in UHPAGroundHit centre, in UHPAGroundHit heel,
            in UHPAGroundHit toe, in UHPAGroundHit inner, in UHPAGroundHit outer, float leg,
            in UHPAGaitSettings settings)
        {
            var fitted = centre;
            if (centre.Valid == 0) return fitted;
            float lift = 0f;
            for (int k = 0; k < 4; k++)
            {
                var hit = k == 0 ? heel : k == 1 ? toe : k == 2 ? inner : outer;
                if (hit.Valid == 0) continue;
                lift = math.max(lift, math.dot(hit.Point - centre.Point, centre.Normal));
            }
            // A rigid sole bridges a gentle concavity by resting on its highest sample. A raised
            // rock outside the plane-agreement budget still requires a different foothold.
            if (lift <= settings.FootholdPlaneToleranceFraction * leg)
                fitted.Point.y += lift / math.max(centre.Normal.y, 1e-4f);
            return fitted;
        }

        public static bool Accept(in UHPAGroundHit centre, in UHPAGroundHit heel,
            in UHPAGroundHit toe, in UHPAGroundHit inner, in UHPAGroundHit outer, float leg,
            in UHPAGaitSettings settings)
        {
            float fraction = SupportFraction(centre, heel, toe, inner, outer, leg, settings);
            if (fraction < settings.FootholdSupportFraction) return false;
            // A missing or lower end/side is an exposed edge. Do not accept half a sole over a ledge.
            // Raised samples also must respect the existing penetration budget, tighter than support scoring.
            float clearance = SoleClearanceFraction * leg;
            for (int k = 0; k < 4; k++)
            {
                var hit = k == 0 ? heel : k == 1 ? toe : k == 2 ? inner : outer;
                if (hit.Valid == 0 || math.dot(hit.Point - centre.Point, centre.Normal) < -settings.FootholdPlaneToleranceFraction * leg
                    || math.dot(hit.Point - centre.Point, centre.Normal) > clearance) return false;
            }
            return true;
        }

        public static float3 FilterNormal(float3 previous, float3 measured, float halfFoot, float leg,
            float dt, in UHPAGaitSettings settings)
        {
            previous = math.normalizesafe(previous, measured);
            float change = math.length(measured - previous) * halfFoot;
            if (settings.MicroTerrainHalfLife <= 0f || change >= settings.MicroTerrainFraction * leg) return measured;
            float alpha = 1f - math.exp(-math.LN2 * dt / settings.MicroTerrainHalfLife);
            // Filtering a normal must not tilt a sole through its support beyond the existing clearance budget.
            alpha = math.max(alpha, 1f - SoleClearanceFraction * leg / math.max(change, 1e-8f));
            return math.normalizesafe(math.lerp(previous, measured, alpha), measured);
        }

        public static float FilterHeight(float previous, float measured, float leg, float dt, in UHPAGaitSettings settings)
        {
            if (settings.MicroTerrainHalfLife <= 0f || math.abs(measured - previous) >= settings.MicroTerrainFraction * leg) return measured;
            float alpha = 1f - math.exp(-math.LN2 * dt / settings.MicroTerrainHalfLife);
            // Filter descent; raising a support must never filter the sole through its surface.
            return math.max(measured, math.lerp(previous, measured, alpha));
        }
    }
}
