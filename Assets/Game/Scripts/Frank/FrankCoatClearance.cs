using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.Frank
{
    /// <summary>Keeps Frank's two-bone attack IK outside the shared coat silhouette.</summary>
    public static class FrankCoatClearance
    {
        // Support planes for the wide sleeves and front of Frank's coat, measured at a .415 m shoulder half-width.
        private const float ShoulderHalfWidth = .415f;
        private const float Side = .475f;
        private const float Corner = .405f;
        private const float Front = .355f;
        private const float CollarHeight = .26f;

        private static Plane ArmPlane(Transform chest, Vector3 shoulder, Vector3 point, float padding = 0f)
        {
            var planes = CoatPlanes(chest, shoulder, padding);
            return MostClear(MostClear(planes.Side, planes.Corner, point), MostClear(planes.Front, planes.Top, point), point);
        }

        private static (Plane Side, Plane Corner, Plane Front, Plane Top) CoatPlanes(Transform chest, Vector3 shoulder, float padding = 0f)
        {
            Vector3 offset = shoulder - chest.position;
            float lateral = Vector3.Dot(offset, chest.right);
            Vector3 outward = lateral >= 0f ? chest.right : -chest.right;
            Vector3 forward = chest.forward;
            float scale = Mathf.Abs(lateral) / ShoulderHalfWidth;
            Plane side = new(outward, chest.position + outward * (Side * scale + padding));
            Vector3 diagonal = (outward + forward).normalized;
            Plane corner = new(diagonal, chest.position + diagonal * (Corner * scale + padding));
            Plane front = new(forward, chest.position + forward * (Front * scale + padding));
            Plane top = new(chest.up, chest.position + chest.up * (CollarHeight * scale + padding));
            return (side, corner, front, top);
        }

        private static Plane MostClear(Plane first, Plane second, Vector3 wrist) =>
            first.GetDistanceToPoint(wrist) >= second.GetDistanceToPoint(wrist) ? first : second;

        public static void Aim(Transform chest, Transform shoulder, Transform elbow, Transform wrist, Vector3 target, Vector3 preferredPole = default)
        {
            if (!chest || !shoulder || !elbow || !wrist) return;
            Vector3 preferred = preferredPole.sqrMagnitude > .001f ? preferredPole : elbow.position - shoulder.position;
            Vector3 authoredWrist = wrist.position;
            Quaternion authoredShoulder = shoulder.localRotation, authoredElbow = elbow.localRotation;
            float authoredClearance = ForearmClearance(chest, shoulder.position, elbow.position, authoredWrist);
            float clearance = Solve(chest, shoulder, elbow, wrist, target, preferred);
            if (clearance >= 0f) return;

            // A straight cross-body reach can leave no room to turn the elbow. Give the wrist a short detour.
            float side = Vector3.Dot(shoulder.position - chest.position, chest.right) / ShoulderHalfWidth;
            Vector3 detour = chest.right * (.075f * side) + chest.forward * (.045f * Mathf.Abs(side));
            Quaternion directShoulder = shoulder.localRotation, directElbow = elbow.localRotation;
            float detourClearance = Solve(chest, shoulder, elbow, wrist, target + detour, preferred);
            if (detourClearance >= 0f) return;

            // The paired pose starts with a cleared authored pose. Keep the closest reachable part of the new motion.
            if (authoredClearance >= 0f && (authoredWrist - target).sqrMagnitude > .0001f)
            {
                for (int step = 1; step <= 2; step++)
                {
                    if (Solve(chest, shoulder, elbow, wrist, Vector3.Lerp(target, authoredWrist, step / 3f), preferred) >= 0f) return;
                }
                shoulder.localRotation = authoredShoulder;
                elbow.localRotation = authoredElbow;
                return;
            }
            if (detourClearance >= clearance) return;
            shoulder.localRotation = directShoulder;
            elbow.localRotation = directElbow;
        }

        public static void AimOnLine(Transform chest, Transform shoulder, Transform elbow, Transform wrist,
            Vector3 start, Vector3 end, float amount, Vector3 preferredPole)
        {
            Vector3 target = ClearStrikePoint(chest, shoulder.position, start, end, amount);
            Solve(chest, shoulder, elbow, wrist, target, preferredPole);
        }

        public static Vector3 ClearStrikePoint(Transform chest, Vector3 shoulder, Vector3 start, Vector3 end, float amount)
        {
            var (side, corner, front, top) = CoatPlanes(chest, shoulder);
            Vector3 target = Vector3.Lerp(start, end, amount);
            if (MostClear(MostClear(side, corner, target), MostClear(front, top, target), target).GetDistanceToPoint(target) >= 0f)
                return target;

            // The straight extension may reach the moving coat sooner. Advance along the same line to clear it.
            float nearest = amount;
            float distance = float.PositiveInfinity;
            FindExit(side);
            FindExit(corner);
            FindExit(front);
            FindExit(top);
            return Vector3.Lerp(start, end, nearest);

            void FindExit(Plane plane)
            {
                float atStart = plane.GetDistanceToPoint(start);
                float travel = plane.GetDistanceToPoint(end) - atStart;
                if (Mathf.Abs(travel) < .0001f) return;
                float exit = -atStart / travel;
                if (exit < 0f || exit > 1f || Mathf.Abs(exit - amount) >= distance) return;
                nearest = exit;
                distance = Mathf.Abs(exit - amount);
            }
        }

        private static float Solve(Transform chest, Transform shoulder, Transform elbow, Transform wrist, Vector3 target, Vector3 preferred)
        {
            Plane support = ArmPlane(chest, shoulder.position, target);
            target += support.normal * Mathf.Max(0f, -support.GetDistanceToPoint(target));
            Vector3 axis = (target - shoulder.position).normalized;
            Vector3 pole = Vector3.ProjectOnPlane(preferred, axis);
            if (pole.sqrMagnitude < .0001f) pole = support.normal;
            ItemCarryPose.SolveArm(shoulder, elbow, wrist, target, pole);

            // Sweep the elbow around the fixed shoulder-to-wrist axis. Every candidate preserves the hit and bone lengths.
            Vector3 centre = shoulder.position + Vector3.Project(elbow.position - shoulder.position, axis);
            Vector3 radial = elbow.position - centre;
            float best = ForearmClearance(chest, shoulder.position, elbow.position, wrist.position);
            if (best >= 0f || radial.sqrMagnitude < .0001f) return best;

            Vector3 clearPole = radial;
            for (int angle = 15; angle <= 180 && best < 0f; angle += 15)
            {
                Vector3 clockwise = Quaternion.AngleAxis(angle, axis) * radial;
                Vector3 counterclockwise = Quaternion.AngleAxis(-angle, axis) * radial;
                Score(clockwise);
                Score(counterclockwise);
            }
            ItemCarryPose.SolveArm(shoulder, elbow, wrist, target, clearPole);
            return best;

            void Score(Vector3 candidate)
            {
                float clearance = ForearmClearance(chest, shoulder.position, centre + candidate, wrist.position);
                if (clearance <= best) return;
                best = clearance;
                clearPole = candidate;
            }
        }

        public static float ForearmClearance(Transform chest, Vector3 shoulder, Vector3 elbow, Vector3 wrist)
        {
            // The cuff/fist is bulkier than the forearm. Use a smaller inset for its centreline.
            const float forearmInset = -.055f;
            Vector3 middle = Vector3.Lerp(elbow, wrist, .5f);
            float joint = ArmPlane(chest, shoulder, elbow, forearmInset).GetDistanceToPoint(elbow);
            float shaft = ArmPlane(chest, shoulder, middle, forearmInset).GetDistanceToPoint(middle);
            return Mathf.Min(joint, shaft);
        }
    }
}
