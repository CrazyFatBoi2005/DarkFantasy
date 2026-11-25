using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [Serializable]
    internal sealed class RouteClearanceSettings
    {
        [SerializeField, Min(.05f), Tooltip("Horizontal radius of the standing body in metres.")]
        private float bodyRadius = .36f;
        [SerializeField, Min(.1f), Tooltip("Standing body height in metres.")]
        private float bodyHeight = 1.7f;
        [SerializeField, Tooltip("Check a centred, route-aligned box in addition to the body capsule.")]
        private bool checkCargo;
        [SerializeField, Tooltip("Cargo width, height and depth in metres.")]
        private Vector3 cargoSize = new Vector3(1, .65f, .85f);
        [SerializeField, Min(0), Tooltip("Height of the bottom of the cargo above the feet.")]
        private float cargoBottom = .6f;
        [SerializeField, Range(0, 80), Tooltip("Maximum floor angle or grade for a transition larger than the step allowance.")]
        private float maxGrade = 45;
        [SerializeField, Min(0), Tooltip("Ignore the grade between samples for rises and drops within this distance.")]
        private float stepAllowance = .18f;
        [SerializeField, Min(.05f), Tooltip("Maximum distance between clearance checks. Reduce it for thin obstacles.")]
        private float spacing = .2f;
        [SerializeField, Min(0), Tooltip("Ground search distance above the authored path.")]
        private float groundAbove = .8f;
        [SerializeField, Min(.05f), Tooltip("Ground search distance below the authored path.")]
        private float groundBelow = 3;
        [SerializeField] private LayerMask groundLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask obstacleLayers = Physics.DefaultRaycastLayers;

        internal RouteClearanceSettings() {}

        internal RouteClearanceSettings(float radius, float height, Vector3? cargo = null)
        {
            bodyRadius = radius;
            bodyHeight = height;
            checkCargo = cargo.HasValue;
            cargoSize = cargo ?? cargoSize;
        }

        internal float BodyRadius => bodyRadius;
        internal float BodyHeight => bodyHeight;
        internal bool CheckCargo => checkCargo;
        internal Vector3 CargoSize => cargoSize;
        internal float CargoBottom => cargoBottom;
        internal float MaxGrade => maxGrade;
        internal float StepAllowance => stepAllowance;
        internal float Spacing => spacing;
        internal float GroundAbove => groundAbove;
        internal float GroundBelow => groundBelow;
        internal int GroundLayers => groundLayers.value;
        internal int ObstacleLayers => obstacleLayers.value;

        internal bool IsValid() =>
            Positive(bodyRadius) && Positive(bodyHeight) && bodyHeight >= 2 * bodyRadius &&
            (!checkCargo || Positive(cargoSize.x) && Positive(cargoSize.y) && Positive(cargoSize.z) && NonNegative(cargoBottom)) &&
            NonNegative(maxGrade) && maxGrade <= 80 && NonNegative(stepAllowance) &&
            Positive(spacing) && spacing >= .05f && NonNegative(groundAbove) &&
            Positive(groundBelow) && float.IsFinite(groundAbove + groundBelow) && groundLayers.value != 0;

        private static bool Positive(float value) => float.IsFinite(value) && value > 0;
        private static bool NonNegative(float value) => float.IsFinite(value) && value >= 0;
    }

    [Flags]
    internal enum RouteClearanceIssue
    {
        None = 0,
        BodyBlocked = 1,
        CargoBlocked = 2,
        Steep = 4,
        MissingGround = 8
    }

    internal readonly struct RouteClearanceSample
    {
        internal readonly Vector3 Position;
        internal readonly RouteClearanceIssue Issues;
        internal readonly Collider BodyObstacle;
        internal readonly Collider CargoObstacle;

        internal RouteClearanceSample(Vector3 position, RouteClearanceIssue issues,
            Collider bodyObstacle = null, Collider cargoObstacle = null)
        {
            Position = position;
            Issues = issues;
            BodyObstacle = bodyObstacle;
            CargoObstacle = cargoObstacle;
        }
    }

    internal sealed class RouteClearanceProbe
    {
        private const float ContactGap = .025f;
        private const int PhysicsBudget = 2048;
        private readonly Scene scene;
        private readonly PhysicsScene physics;
        private readonly RouteClearanceSettings settings;
        private readonly HashSet<Collider> allowedGround;
        private RaycastHit[] groundHits = new RaycastHit[16];
        private Collider[] overlaps = new Collider[16];

        internal RouteClearanceProbe(Scene scene, RouteClearanceSettings settings, IEnumerable<Collider> allowedGround = null)
        {
            this.scene = scene;
            this.settings = settings;
            physics = scene.GetPhysicsScene();
            this.allowedGround = allowedGround == null ? null : new HashSet<Collider>(allowedGround);
        }

        internal bool TryCheck(IEnumerable<IReadOnlyList<Vector3>> routes,
            out List<RouteClearanceSample[]> result, out string error)
        {
            result = new List<RouteClearanceSample[]>();
            error = null;
            if (!scene.isLoaded || !physics.IsValid() || !settings.IsValid())
            {
                error = "Check the scene, body or cargo dimensions, sampling settings and ground layers.";
                return false;
            }

            var curves = new List<List<Vector3>>();
            int budget = RouteClearanceGeometry.SampleBudget;
            foreach (var route in routes)
            {
                if (!RouteClearanceGeometry.TrySample(route, settings.Spacing, budget, out var curve))
                {
                    error = "Each route needs two distinct points and must fit the sampling budget. Increase sample spacing for long paths.";
                    return false;
                }
                curves.Add(curve);
                budget -= curve.Count;
            }
            if (curves.Count == 0)
            {
                error = "Choose a path or add two points.";
                return false;
            }

            Physics.SyncTransforms();
            try
            {
                foreach (var curve in curves) result.Add(CheckCurve(curve));
                return true;
            }
            catch (InvalidOperationException failure)
            {
                result.Clear();
                error = failure.Message;
                return false;
            }
        }

        internal bool TryPickGround(Ray ray, out RaycastHit hit)
        {
            if (!physics.IsValid())
            {
                hit = default;
                return false;
            }
            return TryFindFloor(ray, float.PositiveInfinity, null, out hit);
        }

        private RouteClearanceSample[] CheckCurve(IReadOnlyList<Vector3> curve)
        {
            var samples = new RouteClearanceSample[curve.Count];
            Vector3? previousFloor = null;
            for (int i = 0; i < curve.Count; i++)
            {
                Vector3 point = curve[i];
                var ray = new Ray(point + Vector3.up * settings.GroundAbove, Vector3.down);
                if (!TryFindFloor(ray, settings.GroundAbove + settings.GroundBelow, settings.GroundAbove, out var floor))
                {
                    samples[i] = new RouteClearanceSample(point, RouteClearanceIssue.MissingGround);
                    previousFloor = null;
                    continue;
                }

                var issues = RouteClearanceIssue.None;
                float floorAngle = Vector3.Angle(floor.normal, Vector3.up);
                if (floorAngle > settings.MaxGrade ||
                    previousFloor.HasValue && Mathf.Abs(previousFloor.Value.y - floor.point.y) > settings.StepAllowance &&
                    RouteClearanceGeometry.Grade(previousFloor.Value, floor.point) > settings.MaxGrade)
                    issues |= RouteClearanceIssue.Steep;

                var body = FindBodyObstacle(floor);
                var cargo = settings.CheckCargo ? FindCargoObstacle(curve, i, floor) : null;
                if (body) issues |= RouteClearanceIssue.BodyBlocked;
                if (cargo) issues |= RouteClearanceIssue.CargoBlocked;
                samples[i] = new RouteClearanceSample(floor.point, issues, body, cargo);
                previousFloor = floor.point;
            }
            return samples;
        }

        private Collider FindBodyObstacle(RaycastHit floor)
        {
            float radius = settings.BodyRadius;
            // Avoid making the entire sample float above a wall that was chosen as floor.
            float lift = floor.normal.y > Mathf.Cos(settings.MaxGrade * Mathf.Deg2Rad)
                ? RouteClearanceGeometry.TangentLift(radius, floor.normal) : 0;
            var feet = floor.point + Vector3.up * (ContactGap + lift);
            return FindObstacle(buffer => physics.OverlapCapsule(feet + Vector3.up * radius,
                feet + Vector3.up * (settings.BodyHeight - radius), radius, buffer, settings.ObstacleLayers,
                QueryTriggerInteraction.Ignore));
        }

        private Collider FindCargoObstacle(IReadOnlyList<Vector3> curve, int index, RaycastHit floor)
        {
            Vector3 size = settings.CargoSize;
            var center = floor.point + Vector3.up * (settings.CargoBottom + size.y / 2);
            int from = Mathf.Max(0, index - 1);
            int to = Mathf.Min(curve.Count - 1, index + 1);
            var incoming = Direction(curve[index] - curve[from]);
            var outgoing = Direction(curve[to] - curve[index]);
            var forward = outgoing == Vector3.zero ? incoming : outgoing;
            if (forward == Vector3.zero) forward = Vector3.forward;
            var obstacle = CheckCargoBox(center, size * .5f, forward);
            return obstacle || incoming == Vector3.zero || Mathf.Abs(Vector3.Dot(incoming, forward)) > .999f
                ? obstacle : CheckCargoBox(center, size * .5f, incoming);
        }

        private Collider CheckCargoBox(Vector3 center, Vector3 halfSize, Vector3 direction) =>
            FindObstacle(buffer => physics.OverlapBox(center, halfSize, buffer, Quaternion.LookRotation(direction),
                settings.ObstacleLayers, QueryTriggerInteraction.Ignore));

        private Collider FindObstacle(Func<Collider[], int> query)
        {
            int count = ReadPhysics(query, ref overlaps);
            for (int i = 0; i < count; i++)
            {
                var collider = overlaps[i];
                if (collider && collider.gameObject.scene == scene) return collider;
            }
            return null;
        }

        private bool TryFindFloor(Ray ray, float search, float? targetDistance, out RaycastHit hit)
        {
            int count = ReadPhysics(buffer => physics.Raycast(ray.origin, ray.direction, buffer, search,
                settings.GroundLayers, QueryTriggerInteraction.Ignore), ref groundHits);
            float nearest = float.PositiveInfinity;
            hit = default;
            for (int i = 0; i < count; i++)
            {
                var candidate = groundHits[i];
                var collider = candidate.collider;
                if (!collider || collider.gameObject.scene != scene || candidate.normal.y <= .01f ||
                    allowedGround != null && !allowedGround.Contains(collider)) continue;
                float delta = targetDistance.HasValue ? Mathf.Abs(candidate.distance - targetDistance.Value) : candidate.distance;
                if (delta > nearest || delta == nearest && candidate.distance >= hit.distance) continue;
                nearest = delta;
                hit = candidate;
            }
            return hit.collider;
        }

        private static int ReadPhysics<T>(Func<T[], int> query, ref T[] buffer)
        {
            while (true)
            {
                int count = query(buffer);
                if (count < buffer.Length) return count;
                if (buffer.Length == PhysicsBudget)
                    throw new InvalidOperationException("A physics query has too many hits. Narrow the selected layers.");
                Array.Resize(ref buffer, Mathf.Min(buffer.Length * 2, PhysicsBudget));
            }
        }

        private static Vector3 Direction(Vector3 delta) => new Vector3(delta.x, 0, delta.z).normalized;
    }
}
