using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// The authored way of one raven: where it comes from, where it lands (or which vent hatch it uses) and how it leaves.
    /// There is no free-flight AI. The designer places Transforms; the raven follows a smooth path through them.
    /// All positions are scene Transforms, so every machine has the same route without sending coordinates.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintRavenRoute : MonoBehaviour
    {
        private static readonly Dictionary<string, HintRavenRoute> registry = new Dictionary<string, HintRavenRoute>();
        public static HintRavenRoute Find(string id) => id != null && registry.TryGetValue(id, out var r) && r != null ? r : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { registry.Clear(); }

        [SerializeField] private string id = "route";
        [Tooltip("Waypoints from far away to near the perch, in flight order. The perch itself is appended automatically.")]
        [SerializeField] private Transform[] approach = Array.Empty<Transform>();
        [Tooltip("Landing spot. Its forward axis is the direction the raven faces while perched.")]
        [SerializeField] private Transform perch;
        [Tooltip("Waypoints after take-off, in flight order. The last one is where the raven disappears.")]
        [SerializeField] private Transform[] departure = Array.Empty<Transform>();
        [SerializeField, Min(.5f)] private float flightSpeed = 6f;
        [Tooltip("Extra time for the flare and touch-down at the end of the approach.")]
        [SerializeField, Min(0f)] private float landSeconds = .7f;
        [Tooltip("Time of the hop from the perch before the departure flight begins.")]
        [SerializeField, Min(0f)] private float takeOffSeconds = .55f;
        [Tooltip("Radius used when the route is checked against geometry.")]
        [SerializeField, Min(.05f)] private float clearanceRadius = .3f;
        [Tooltip("Only for hatch encounters: the vent hatch the raven uses instead of the flight path.")]
        [SerializeField] private HintVentHatch hatch;

        private HintPath approachPath, departurePath;

        public string Id => id;
        public Transform Perch => perch;
        public HintVentHatch Hatch => hatch;
        public int ApproachCount { get { int n = 0; foreach (var t in approach) if (t != null) n++; return n; } }
        public int DepartureCount { get { int n = 0; foreach (var t in departure) if (t != null) n++; return n; } }
        public float FlightSpeed => flightSpeed;
        public float LandSeconds => landSeconds;
        public float TakeOffSeconds => takeOffSeconds;
        public float ClearanceRadius => clearanceRadius;

        private void OnEnable()
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            if (registry.TryGetValue(id, out var other) && other != null && other != this) Debug.LogWarning("[Hints] Duplicate raven route id '" + id + "'.", this);
            registry[id] = this;
        }
        private void OnDisable() { if (id != null && registry.TryGetValue(id, out var r) && r == this) registry.Remove(id); }

        /// <summary>Forgets the cached paths (call after moving waypoints at runtime).</summary>
        public void Rebuild() { approachPath = departurePath = null; }

        /// <summary>Where the raven stands. In hatch mode this is the hatch bird spot.</summary>
        public Vector3 PerchPosition(HintArrivalMode mode)
            => mode == HintArrivalMode.VentHatch && hatch != null ? hatch.BirdSpot.position : perch != null ? perch.position : transform.position;

        public Quaternion PerchRotation(HintArrivalMode mode)
            => mode == HintArrivalMode.VentHatch && hatch != null ? hatch.BirdSpot.rotation : perch != null ? perch.rotation : transform.rotation;

        public HintPath ApproachPath(HintArrivalMode mode)
        {
            if (approachPath != null && mode == HintArrivalMode.Flight) return approachPath;
            var pts = new List<Vector3>();
            if (mode == HintArrivalMode.VentHatch && hatch != null) { pts.Add(hatch.InsidePoint.position); pts.Add(hatch.BirdSpot.position); return HintPath.FromWaypoints(pts, .1f, false); }
            foreach (var t in approach) if (t != null) pts.Add(t.position);
            pts.Add(PerchPosition(HintArrivalMode.Flight));
            return approachPath = HintPath.FromWaypoints(pts);
        }

        public HintPath DeparturePath(HintArrivalMode mode)
        {
            if (departurePath != null && mode == HintArrivalMode.Flight) return departurePath;
            var pts = new List<Vector3>();
            if (mode == HintArrivalMode.VentHatch && hatch != null)
            {
                pts.Add(hatch.BirdSpot.position); pts.Add(hatch.InsidePoint.position);
                foreach (var t in hatch.ExitPath) if (t != null) pts.Add(t.position);
                return HintPath.FromWaypoints(pts, .15f, false);
            }
            pts.Add(PerchPosition(HintArrivalMode.Flight));
            foreach (var t in departure) if (t != null) pts.Add(t.position);
            if (pts.Count == 1) pts.Add(pts[0] + Vector3.up * 4f);
            return departurePath = HintPath.FromWaypoints(pts);
        }

        public float ArriveSeconds(HintArrivalMode mode)
        {
            if (mode == HintArrivalMode.VentHatch && hatch != null) return hatch.EmergeSeconds;
            return Mathf.Max(.8f, ApproachPath(mode).Length / flightSpeed + landSeconds);
        }

        public float LeaveSeconds(HintArrivalMode mode)
        {
            if (mode == HintArrivalMode.VentHatch && hatch != null)
            {
                var exit = DeparturePath(mode);
                return hatch.WithdrawSeconds + Mathf.Max(0f, exit.Length - Vector3.Distance(hatch.BirdSpot.position, hatch.InsidePoint.position)) / flightSpeed;
            }
            return Mathf.Max(.8f, takeOffSeconds + DeparturePath(mode).Length / flightSpeed);
        }

        /// <summary>
        /// Sweeps both paths against geometry. Returns true when both are clear. Triggers are ignored, so the raven's own
        /// placeholders and areas never block. A hatch route validates the flap volume instead.
        /// </summary>
        public bool Validate(HintArrivalMode mode, out string report, int layerMask = ~0)
        {
            if (mode == HintArrivalMode.VentHatch)
            {
                if (hatch == null) { report = "Route '" + id + "': no vent hatch assigned."; return false; }
                return hatch.ValidateClearance(out report, layerMask);
            }
            if (perch == null) { report = "Route '" + id + "': no perch assigned."; return false; }
            float a = ApproachPath(mode).FirstBlockedDistance(clearanceRadius, layerMask);
            float d = DeparturePath(mode).FirstBlockedDistance(clearanceRadius, layerMask);
            report = "Route '" + id + "': approach " + (a < 0 ? "clear" : "blocked at " + a.ToString("0.0") + " m")
                + ", departure " + (d < 0 ? "clear" : "blocked at " + d.ToString("0.0") + " m") + ".";
            return a < 0f && d < 0f;
        }

        /// <summary>Creates a route with child Transforms for the given points (editor builders and tests).</summary>
        public static HintRavenRoute Create(string routeId, Vector3[] approachPoints, Vector3 perchPosition, float perchYaw, Vector3[] departurePoints, Transform parent = null)
        {
            var go = new GameObject("Raven route " + routeId);
            // Inactive while it is filled in: OnEnable registers the route under its id, so it must run only after the id is set.
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            var route = go.AddComponent<HintRavenRoute>();
            route.id = routeId;
            route.approach = MakePoints(go.transform, "approach", approachPoints);
            var p = new GameObject("perch").transform; p.SetParent(go.transform, false);
            p.position = perchPosition; p.rotation = Quaternion.Euler(0f, perchYaw, 0f);
            route.perch = p;
            route.departure = MakePoints(go.transform, "departure", departurePoints);
            go.SetActive(true);
            return route;
        }

        private static Transform[] MakePoints(Transform parent, string prefix, Vector3[] points)
        {
            points = points ?? Array.Empty<Vector3>();
            var result = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var t = new GameObject(prefix + " " + (i + 1)).transform; t.SetParent(parent, false); t.position = points[i]; result[i] = t;
            }
            return result;
        }

        /// <summary>Serialized fields are settable through SerializedObject: id, approach, perch, departure, hatch, flightSpeed, landSeconds, takeOffSeconds, clearanceRadius.</summary>
        public void UseHatch(HintVentHatch value) { hatch = value; Rebuild(); }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.6f, .8f, 1f);
            DrawPath(approach, perch != null ? perch.position : (Vector3?)null, true);
            Gizmos.color = new Color(1f, .7f, .4f);
            var list = new List<Transform>(); if (perch != null) list.Add(perch); list.AddRange(departure);
            DrawPath(list.ToArray(), null, false);
            if (perch != null) { Gizmos.color = Color.white; Gizmos.DrawWireSphere(perch.position, .2f); Gizmos.DrawRay(perch.position, perch.forward * .5f); }
        }
        private static void DrawPath(Transform[] points, Vector3? last, bool appendLast)
        {
            Vector3? prev = null;
            foreach (var t in points) { if (t == null) continue; if (prev.HasValue) Gizmos.DrawLine(prev.Value, t.position); prev = t.position; }
            if (appendLast && prev.HasValue && last.HasValue) Gizmos.DrawLine(prev.Value, last.Value);
        }
    }
}
