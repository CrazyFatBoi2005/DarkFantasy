using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Body-relative running-hurdle and obstacle-approach rules; sources and limits in vault.md.</summary>
    public static partial class VaultCycle
    {
        // The experiment measures L to the standing greater trochanter, including ankle/sole height.
        // Map that measurement to this rig's standing pelvis landmark, rather than segment reach alone.
        public static float StandingLegHeight(in UHPABodyData body)
            => math.max(body.MinimumLegReach, body.HipsReference.y
                - .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y));

        public static float HurdleHeightLimit(in UHPABodyData body, in UHPAGaitSettings s)
            => s.HurdleMaximumLegFraction * StandingLegHeight(body);

        public static bool IsHurdle(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s)
            => o.Height > 0f && o.Height <= HurdleHeightLimit(body, s);

        public static float ApproachSpeedFraction(in UHPAVaultObstacle o, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float floor = .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            float chest = math.max(body.ChestReference.y, .5f * (body.LeftArm.UpperReference.y + body.RightArm.UpperReference.y)) - floor;
            float onset = s.VaultSlowHeightFraction * body.Height;
            return math.lerp(1f, s.VaultSlowSpeedFraction, S(math.saturate((o.Height - onset) / math.max(chest - onset, 1e-4f))));
        }

        public static float HurdleAbduction(in UHPALimbData leg, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float down = leg.UpperLength * math.cos(math.radians(s.JumpTrailHipDegrees));
            float allowed = math.max(0f, (s.VaultPelvisRadiusFraction - s.VaultThighRadiusFraction) * body.Height
                + leg.UpperReference.y - body.HipsReference.y);
            return math.acos(math.saturate(allowed / math.max(down, 1e-4f)));
        }

        private static quaternion HurdleAbductionRotation(in UHPALimbData leg, in UHPABodyData body, in UHPAGaitSettings s)
            => quaternion.RotateZ((leg.UpperRole == body.LeftLeg.UpperRole ? -1f : 1f) * HurdleAbduction(leg, body, s));

        public static quaternion HurdleLegRotation(in UHPAVaultState v, in UHPABodyData body,
            in UHPALimbData leg, quaternion pelvis, float time)
        {
            bool left = leg.UpperRole == body.LeftLeg.UpperRole;
            if (v.Hurdle == 0 || left != (v.TrailLeft != 0)) return pelvis;
            float enter = math.smoothstep(0f, 1f, (time - v.ToeOff) / math.max(v.CrossStart - v.ToeOff, 1e-3f));
            float exit = 1f - S((time - v.CrossEnd) / math.max(v.End - v.CrossEnd, 1e-3f));
            return math.mul(pelvis, quaternion.RotateZ((left ? -1f : 1f) * v.HurdleAbduction * enter * exit));
        }

        /// <summary>Running-jump split adapted only as far as needed for the measured obstacle.
        /// Raise the lead thigh, or fold the trailing knee, before adding a larger body jump.
        /// The ordinary running jump and all hand-vault angles are unchanged.</summary>
        public static float3 HurdleAnkleOffset(in UHPALimbData leg, in UHPABodyData body,
            in UHPAGaitSettings s, bool lead, float obstacleHeight)
        {
            float hip = math.radians(lead ? s.JumpLeadHipDegrees : s.JumpTrailHipDegrees);
            float knee = math.radians(s.JumpFlightKneeDegrees);
            float floor = .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            float jointHeight = leg.UpperReference.y - floor - s.PelvisRestLowerFraction * body.MinimumLegReach;
            float bottom = 0f;
            for (int point = 0; point < 4; point++)
                bottom = math.min(bottom, FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point).y);
            float target = obstacleHeight + s.VaultClearanceFraction * body.MinimumLegReach - jointHeight - bottom;
            target = math.max(target, -s.VaultPelvisRadiusFraction * body.Height - bottom);
            float low = lead ? hip : knee;
            // Reuse the existing anatomical ceiling; this is a geometric search bound, not a new style angle.
            float high = lead ? math.radians(116f) : leg.FlexionLimitsRadians.y;
            high = math.max(low, high);
            for (int sample = 0; sample < 12; sample++)
            {
                float mid = .5f * (low + high);
                float h = lead ? mid : hip, k = lead ? knee : mid;
                float y = -leg.UpperLength * math.cos(h) - leg.LowerLength * math.cos(h - k);
                if (y < target) low = mid; else high = mid;
            }
            if (lead) hip = high; else knee = high;
            float3 offset = new float3(0f, -leg.UpperLength * math.cos(hip) - leg.LowerLength * math.cos(hip - knee),
                leg.UpperLength * math.sin(hip) + leg.LowerLength * math.sin(hip - knee));
            if (!lead) offset = math.mul(HurdleAbductionRotation(leg, body, s), offset);
            offset = math.lerp(leg.EndReference - leg.UpperReference, offset, 2f * s.JumpSplitFraction);
            quaternion plane = lead ? quaternion.identity : HurdleAbductionRotation(leg, body, s);
            return MantleCycle.KeepLegSpan(leg, float3.zero, plane, offset,
                MantleCycle.MinimumLegFraction * body.MinimumLegReach, .95f * math.min(body.MinimumLegReach, leg.Reach));
        }

        private static float3 FlightOffset(in UHPALimbData leg, in UHPABodyData body, in UHPAGaitSettings s,
            bool hurdle, bool lead, float height)
            => hurdle ? HurdleAnkleOffset(leg, body, s, lead, height) : TuckOffset(body, s);

        public static float3 HurdleApproachLanding(float3 target, in UHPALimbData leg,
            in UHPABodyData body, in UHPAGaitSettings s, in UHPAGaitInput input)
        {
            var o = input.Vault.Obstacle;
            if (input.Vault.Armed == 0 || o.Valid == 0 || !IsHurdle(o, body, s)
                || math.dot(input.RootPosition - o.EdgePoint, o.Into) >= 0f) return target;
            float3 toeOffset = leg.EndReference - leg.ContactReference
                + FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, 1);
            float legHeight = StandingLegHeight(body);
            float speed = math.max(0f, math.dot(input.ActualVelocity, o.Into));
            float speedScale = speed / (s.HurdleReferenceSpeed * math.sqrt(s.Gravity * legHeight));
            float before = -s.HurdleTakeoffLegFraction * legHeight * speedScale
                - math.dot(math.mul(input.RootRotation, toeOffset), o.Into);
            float depth = math.dot(target - o.EdgePoint, o.Into);
            return target - o.Into * math.max(0f, depth - before);
        }

    }
}
