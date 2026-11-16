using UHPA.Animation;
using UHPA.Baked;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Pure, bounded plane constraints. No collider reads, search, allocation, or skeleton names.</summary>
    public static class WallAvoidance
    {
        private static bool Empty(in UHPAWallPlanes walls)
            => walls.Front.Valid == 0 && walls.Back.Valid == 0 && walls.Left.Valid == 0 && walls.Right.Valid == 0;

        public static float3 ConstrainPoint(float3 point, in UHPAWallPlanes planes, float clearance)
        {
            for (int pass = 0; pass < 16; pass++)
            {
                float3 start = point;
                for (int i = 0; i < 4; i++)
                {
                    var plane = planes.Get(i);
                    if (plane.Valid == 0) continue;
                    float3 n = math.normalizesafe(plane.Normal);
                    point += n * math.max(0f, clearance - math.dot(point - plane.Point, n));
                }
                if (math.distancesq(start, point) < 1e-14f) break;
            }
            return point;
        }

        public static float3 ConstrainSole(float3 ankle, quaternion rotation, in UHPALimbData limb,
            float length, in UHPAWallPlanes walls, float clearance)
        {
            quaternion sole = math.mul(rotation, math.inverse(limb.EndRotationInRoot));
            for (int pass = 0; pass < 16; pass++)
            {
                float3 start = ankle;
                for (int i = 0; i < 4; i++)
                {
                    var plane = walls.Get(i);
                    if (plane.Valid == 0) continue;
                    float3 n = math.normalizesafe(plane.Normal);
                    float minimum = float.MaxValue;
                    for (int k = 0; k < 4; k++)
                        minimum = math.min(minimum, math.dot(ankle + math.mul(sole, FootClearance.SoleOffset(limb, length, k)) - plane.Point, n));
                    ankle += n * math.max(0f, clearance - minimum);
                }
                if (math.distancesq(start, ankle) < 1e-14f) break;
            }
            return ankle;
        }

        public static float3 Landing(float3 contact, quaternion rotation, in UHPALimbData limb,
            in UHPABodyData body, in UHPAGaitSettings settings, in UHPAWallSample walls)
        {
            if (walls.Valid == 0) return contact;
            quaternion sole = math.mul(rotation, math.inverse(limb.EndRotationInRoot));
            float3 offset = math.mul(sole, limb.EndReference - limb.ContactReference);
            return ConstrainSole(contact + offset, rotation, limb, settings.FootLengthHeightFraction * body.Height,
                walls.Feet, settings.WallFootClearanceFraction * body.MinimumLegReach) - offset;
        }

        public static void AdvanceBrace(ref UHPAWallBraceState brace, in UHPAGaitInput before,
            in UHPAGaitInput input, in UHPABodyData body, in UHPAGaitSettings settings, bool excluded)
        {
            if (excluded || input.Walls.Valid == 0) { brace = default; return; }
            if (brace.Active != 0)
            {
                brace.Seconds += input.DeltaTime;
                float reach = settings.WallBraceReachSeconds;
                float release = settings.WallBraceReturnSeconds;
                float end = reach + settings.WallBraceSeconds + release;
                brace.Weight = GaitMath.SmootherStep(brace.Seconds / reach)
                    * GaitMath.SmootherStep((end - brace.Seconds) / release);
                if (brace.Seconds >= end) { brace.Active = 0; brace.Weight = 0f; }
                return;
            }
            float minimum = math.sqrt(settings.WallBraceFroude * settings.Gravity * body.MinimumLegReach);
            float best = float.MaxValue;
            bool observedArmedFace = false;
            for (int k = 0; k < 4; k++)
            {
                var hit = input.Walls.Chest.Get(k);
                if (hit.Valid == 0) continue;
                float3 normal = math.normalizesafe(hit.Normal);
                float toward = -math.dot(before.ActualVelocity, normal);
                float now = -math.dot(input.ActualVelocity, normal);
                // The root belongs to the controller: react only to an actual lost velocity into the face,
                // never to merely walking close alongside it or to a distant wall in the query range.
                if (now < -minimum * .5f) { brace.Armed = 0; continue; }
                if (toward >= minimum && math.dot(input.RootPosition - hit.Point, normal) < math.max(body.LeftArm.Reach, body.RightArm.Reach))
                {
                    brace.Armed = 1;
                    brace.Normal = normal;
                }
                observedArmedFace |= brace.Armed != 0 && math.dot(brace.Normal, normal) > .99f
                    && math.dot(input.RootPosition - hit.Point, normal) < math.max(body.LeftArm.Reach, body.RightArm.Reach);
                if (brace.Armed == 0 || math.dot(brace.Normal, normal) < .99f || now > minimum * .5f || now < -minimum * .5f) continue;
                for (int side = 0; side < 2; side++)
                {
                    if ((side == 0 ? input.LeftHandHeld : input.RightHandHeld) != 0) continue;
                    var arm = side == 0 ? body.LeftArm : body.RightArm;
                    float3 shoulder = input.RootPosition + math.mul(input.RootRotation, arm.UpperReference);
                    float distance = math.dot(shoulder - hit.Point, normal);
                    if (distance < 0f || distance > settings.WallBraceReachFraction * arm.Reach || distance >= best) continue;
                    float3 palm = shoulder - normal * distance;
                    // Contact below the shoulder by half the measured upper-arm length: chest-level,
                    // elbow below/outside it, rather than an outstretched locked elbow.
                    palm.y -= settings.WallBraceShoulderDropFraction * arm.UpperLength;
                    if (math.distance(palm, shoulder) > .95f * arm.Reach) continue;
                    best = distance;
                    brace = new UHPAWallBraceState { Active = 1, Left = (byte)(side == 0 ? 1 : 0), Palm = palm, Normal = normal };
                }
            }
            if (brace.Active == 0 && !observedArmedFace) brace.Armed = 0;
        }

        public static quaternion PalmOnWall(in UHPALimbData arm, float3 normal, float side)
        {
            quaternion flat = PalmOrientation.PalmDownInRoot(arm, normal);
            float3 fingers = -side * math.cross(arm.PalmNormalLocal, arm.PalmThumbAxisLocal);
            float3 axis = math.normalizesafe(normal, new float3(0, 0, -1));
            float3 from = math.normalizesafe(math.rotate(flat, fingers));
            float3 up = math.normalizesafe(new float3(0, 1, 0) - axis * axis.y, from);
            float angle = math.atan2(math.dot(axis, math.cross(from, up)), math.dot(from, up));
            return math.mul(quaternion.AxisAngle(axis, angle), flat);
        }

        private static float3 NeutralHand(in UHPALimbData arm, in UHPABodyData body, float elbow, float side)
        {
            var leg = side < 0f ? body.LeftLeg : body.RightLeg;
            var profile = side < 0f ? body.LeftArmClearance : body.RightArmClearance;
            float midline = .5f * (body.LeftArm.UpperReference.x + body.RightArm.UpperReference.x);
            float lateral = side * (side * math.max(math.abs(arm.UpperReference.x), math.abs(leg.UpperReference.x)) - midline) + .06f * arm.Reach;
            ArmClearanceTargets.Resolve(arm, profile, side, midline, lateral, 0f, elbow, out var target, out _);
            return target - arm.UpperReference;
        }

        private static float SwingScale(float3 shoulder, float3 neutral, in UHPAWallPlanes walls,
            float clearance, quaternion rootRotation)
        {
            float factor = 1f;
            float3 right = math.rotate(rootRotation, new float3(1, 0, 0));
            for (int i = 0; i < 4; i++)
            {
                var hit = walls.Get(i);
                if (hit.Valid == 0 || math.abs(math.dot(hit.Normal, right)) < math.SQRT2 * .5f) continue;
                float outboard = math.max(0f, -math.dot(neutral - shoulder, hit.Normal));
                float room = math.dot(shoulder - hit.Point, hit.Normal) - clearance;
                if (outboard > 1e-5f) factor = math.min(factor, math.saturate(room / outboard));
            }
            return factor;
        }

        /// <summary>Convert the ordinary shoulder-relative arm only when the environment owns its target.</summary>
        public static UHPALimbTarget Hand(UHPALimbTarget baseline, in UHPAHandGaitOutput hand,
            in UHPALimbData arm, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input,
            in UHPAGaitOutput output, in UHPAWallBraceState brace, float side, ref float swingScale)
        {
            if (input.Walls.Valid == 0 || baseline.Weight <= 0f) return baseline;
            if (brace.Active == 0 && swingScale >= 1f - 1e-5f && Empty(input.Walls.Chest) && Empty(input.Walls.Hands))
                return baseline;
            quaternion torso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians), quaternion.RotateX(output.TorsoLeanRadians));
            float3 shoulder = MantleCycle.ShoulderInRoot(body, arm, body.HipsReference + output.PelvisOffsetInRoot, output.PelvisRotation, torso);
            float3 rootTarget = shoulder + baseline.Position;
            float3 world = input.RootPosition + math.rotate(input.RootRotation, rootTarget);
            float3 originalWorld = world;
            float depth = CrawlContact.PalmDepth(arm, body, settings);
            float clearance = settings.WallHandClearanceFraction * body.MinimumLegReach + depth;
            float3 constrained = world;
            for (int i = 0; i < 8; i++)
            {
                float3 previous = constrained;
                constrained = ConstrainPoint(ConstrainPoint(constrained, input.Walls.Chest, clearance), input.Walls.Hands, clearance);
                if (math.distancesq(previous, constrained) < 1e-14f) break;
            }
            float3 neutralOffset = NeutralHand(arm, body, hand.ElbowRadians, side);
            float3 neutralWorld = input.RootPosition + math.rotate(input.RootRotation,
                shoulder + math.rotate(math.mul(torso, output.PelvisRotation), neutralOffset));
            float3 worldShoulder = input.RootPosition + math.rotate(input.RootRotation, shoulder);
            float targetScale = math.min(SwingScale(worldShoulder, neutralWorld, input.Walls.Chest, clearance, input.RootRotation),
                SwingScale(worldShoulder, neutralWorld, input.Walls.Hands, clearance, input.RootRotation));
            swingScale = math.lerp(swingScale, targetScale, GaitMath.Response(input.DeltaTime, settings.SpeedResponseSeconds));
            if (swingScale < 1f - 1e-5f)
            {
                float3 forward = math.rotate(input.RootRotation, new float3(0, 0, 1));
                world -= forward * math.dot(world - neutralWorld, forward) * (1f - swingScale);
                constrained = ConstrainPoint(ConstrainPoint(world, input.Walls.Chest, clearance), input.Walls.Hands, clearance);
            }
            bool bracing = brace.Active != 0 && (side < 0f) == (brace.Left != 0);
            float weight = bracing ? brace.Weight : 0f;
            if (weight == 0f && math.distancesq(originalWorld, constrained) < 1e-12f) return baseline;
            quaternion inverse = math.inverse(input.RootRotation);
            float3 normal = math.rotate(inverse, brace.Normal);
            float3 target = math.lerp(constrained, brace.Palm + brace.Normal * depth, weight);
            baseline.Position = math.rotate(inverse, target - input.RootPosition);
            baseline.PositionRelativeToUpper = 0;
            baseline.Rotation = math.slerp(PalmOrientation.MedialInRoot(arm, hand.ElbowInRoot - arm.UpperReference,
                hand.TargetInRoot - arm.UpperReference, math.mul(torso, output.PelvisRotation), side),
                bracing ? PalmOnWall(arm, normal, side) : arm.EndRotationInRoot, weight);
            baseline.RotationRelativeToLower = 0;
            baseline.ContactNormal = normal;
            baseline.ContactDepth = weight >= 1f - 1e-5f ? depth : 0f;
            baseline.BendHint = math.lerp(baseline.BendHint, new float3(side * .4f, -1f, -.5f), weight);
            return baseline;
        }
    }
}
