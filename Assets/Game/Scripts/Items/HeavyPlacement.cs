using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Items
{
    /// <summary>Gravity-supported, aim-selected placement with one reused world-space outline.</summary>
    public sealed class HeavyPlacement : System.IDisposable
    {
        private readonly Transform owner;
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[32];
        private readonly Vector3[] corners = new Vector3[8];
        private readonly Vector3[] path = new Vector3[16];
        private readonly Vector2[] contacts = new Vector2[33];
        private readonly LineRenderer line;
        private readonly GameObject root;
        private static readonly int[] edges = {0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
        public HeavyPlacement(Transform owner, int layer)
        {
            this.owner = owner;
            root = new GameObject("Heavy item placement") { hideFlags = HideFlags.DontSave, layer = layer };
            line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = Resources.Load<Material>("ThrowPreview");
            line.positionCount = path.Length; line.useWorldSpace = true; line.widthMultiplier = .012f;
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off; line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            line.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            root.SetActive(false);
        }

        private bool Ignore(Collider c, HeldItem item) => c == null || c.transform.IsChildOf(owner) || c.transform.IsChildOf(item.transform);

        public static Vector3 ApproachAngles(Vector3 current, Vector3 target, float deltaTime, float response)
        {
            float blend = 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) / Mathf.Max(.001f, response));
            return new Vector3(Mathf.LerpAngle(current.x, target.x, blend),
                Mathf.LerpAngle(current.y, target.y, blend), Mathf.LerpAngle(current.z, target.z, blend));
        }

        public static Vector3 ResolveAngles(Vector3 degrees, bool snap)
        {
            if (!snap) return degrees;
            return new Vector3(Mathf.Round(degrees.x / 15f) * 15f,
                Mathf.Round(degrees.y / 15f) * 15f, Mathf.Round(degrees.z / 15f) * 15f);
        }

        public static Quaternion SurfaceRotation(Vector3 normal, Vector3 facing, Vector3 degrees)
        {
            Vector3 forward = Vector3.ProjectOnPlane(facing, normal).normalized;
            if (forward.sqrMagnitude < .5f) forward = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
            return Quaternion.LookRotation(forward, normal) * Quaternion.AngleAxis(degrees.y, Vector3.up)
                * Quaternion.AngleAxis(degrees.x, Vector3.right) * Quaternion.AngleAxis(degrees.z, Vector3.forward);
        }

        public static bool SurfaceCanHold(Vector3 normal, float friction)
        {
            float up = Vector3.Dot(normal.normalized, Vector3.up);
            return up > .5f && Mathf.Sqrt(Mathf.Max(0f, 1f - up * up)) <= up * Mathf.Max(0f, friction) + .03f;
        }

        /// <summary>Gravity projection must be inside a non-degenerate convex support footprint.</summary>
        public static bool IsSupported(Vector2 centreOfMass, Vector2[] points, int count, float margin = .005f)
        {
            if (points == null || count < 3 || count > points.Length) return false;
            bool area = false;
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++)
                {
                    Vector2 edge = points[b] - points[a];
                    float length = edge.magnitude;
                    if (length < .0001f) continue;
                    bool positive = false, negative = false;
                    for (int c = 0; c < count; c++)
                    {
                        Vector2 delta = points[c] - points[a];
                        float cross = edge.x * delta.y - edge.y * delta.x;
                        positive |= cross > .00001f; negative |= cross < -.00001f;
                        area |= Mathf.Abs(cross) > .0001f;
                    }
                    Vector2 query = centreOfMass - points[a];
                    float side = edge.x * query.y - edge.y * query.x;
                    if (!negative && positive && side < -margin * length) return false;
                    if (!positive && negative && side > margin * length) return false;
                }
            return area;
        }

        private static float Friction(HeldItem item, Collider support)
        {
            var own = item.GetComponent<Collider>();
            var a = own != null ? own.sharedMaterial : null;
            var b = support != null ? support.sharedMaterial : null;
            float first = a != null ? a.staticFriction : .6f, second = b != null ? b.staticFriction : .6f;
            var mode = (PhysicsMaterialCombine)Mathf.Max(a != null ? (int)a.frictionCombine : 0,
                b != null ? (int)b.frictionCombine : 0);
            switch (mode)
            {
                case PhysicsMaterialCombine.Maximum: return Mathf.Max(first, second);
                case PhysicsMaterialCombine.Minimum: return Mathf.Min(first, second);
                case PhysicsMaterialCombine.Multiply: return first * second;
                default: return (first + second) * .5f;
            }
        }

        public bool Find(HeldItem item, Camera view, float distance, out Vector3 position, out Quaternion rotation,
            out Vector3 centre, out Vector3 half, Vector3 rotationDegrees = default)
        {
            Bounds bounds = item.CarryLocalBounds;
            Vector3 rawScale = item.transform.lossyScale;
            Vector3 scale = new Vector3(Mathf.Abs(rawScale.x), Mathf.Abs(rawScale.y), Mathf.Abs(rawScale.z));
            half = Vector3.Scale(bounds.extents, scale);
            Ray ray = view != null ? view.ViewportPointToRay(new Vector3(.5f, .5f))
                : new Ray(owner.position + Vector3.up * 1.3f, (owner.forward - Vector3.up).normalized);
            int count = Physics.RaycastNonAlloc(ray, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            bool found = false; RaycastHit support = default; float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
                if (!Ignore(hits[i].collider, item) && hits[i].distance < nearest)
                { support = hits[i]; nearest = support.distance; found = true; }
            Vector3 normal = found && support.normal.y > .01f ? support.normal : Vector3.up;
            rotation = SurfaceRotation(normal, owner.forward, rotationDegrees);
            Vector3 x = rotation * Vector3.right, y = rotation * Vector3.up, z = rotation * Vector3.forward;
            float extent = Mathf.Abs(Vector3.Dot(x, normal)) * half.x
                + Mathf.Abs(Vector3.Dot(y, normal)) * half.y + Mathf.Abs(Vector3.Dot(z, normal)) * half.z;
            centre = (found ? support.point : ray.GetPoint(distance)) + normal * (extent + .008f);
            position = centre - rotation * Vector3.Scale(bounds.center, scale);
            if (!found || count == hits.Length || !SurfaceCanHold(support.normal, Friction(item, support.collider))) return false;

            Vector3 clearance = new Vector3(Mathf.Max(.001f, half.x - .004f), Mathf.Max(.001f, half.y - .004f),
                Mathf.Max(.001f, half.z - .004f));
            int occupied = Physics.OverlapBoxNonAlloc(centre, clearance, overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            if (occupied == overlaps.Length) return false;
            for (int i = 0; i < occupied; i++) if (!Ignore(overlaps[i], item)) return false;

            Vector3 worldHalf = Abs(x) * half.x + Abs(y) * half.y + Abs(z) * half.z;
            int contactCount = 0;
            for (int ix = -2; ix <= 2; ix++)
                for (int iz = -2; iz <= 2; iz++)
                {
                    Vector3 start = centre + new Vector3(ix * worldHalf.x * .4f, worldHalf.y + .05f, iz * worldHalf.z * .4f);
                    if (BottomPoint(start, centre, rotation, half, out Vector3 bottom))
                        AddContact(bottom, item, ref contactCount);
                }
            for (int i = 0; i < 8; i++)
                AddContact(centre + rotation * new Vector3((i & 1) == 0 ? -half.x : half.x,
                    (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z), item, ref contactCount);
            var body = item.GetComponent<Rigidbody>();
            Vector3 mass = body != null ? position + rotation * Vector3.Scale(body.centerOfMass, scale) : centre;
            return IsSupported(new Vector2(mass.x, mass.z), contacts, contactCount);
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private static bool BottomPoint(Vector3 start, Vector3 centre, Quaternion rotation, Vector3 half, out Vector3 bottom)
        {
            Quaternion inverse = Quaternion.Inverse(rotation);
            Vector3 origin = inverse * (start - centre), direction = inverse * Vector3.down;
            float enter = float.NegativeInfinity, exit = float.PositiveInfinity;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(direction[axis]) < .000001f)
                { if (Mathf.Abs(origin[axis]) > half[axis]) { bottom = default; return false; } continue; }
                float a = (-half[axis] - origin[axis]) / direction[axis];
                float b = (half[axis] - origin[axis]) / direction[axis];
                enter = Mathf.Max(enter, Mathf.Min(a, b)); exit = Mathf.Min(exit, Mathf.Max(a, b));
            }
            bottom = start + Vector3.down * exit;
            return exit >= Mathf.Max(enter, 0f) && !float.IsInfinity(exit);
        }

        private void AddContact(Vector3 point, HeldItem item, ref int contactCount)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .04f, Vector3.down, hits, .08f,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return;
            float nearest = float.PositiveInfinity; RaycastHit contact = default; bool found = false;
            for (int i = 0; i < count; i++)
                if (!Ignore(hits[i].collider, item) && hits[i].distance < nearest)
                { nearest = hits[i].distance; contact = hits[i]; found = true; }
            if (found && SurfaceCanHold(contact.normal, Friction(item, contact.collider))
                && contactCount < contacts.Length)
                contacts[contactCount++] = new Vector2(contact.point.x, contact.point.z);
        }

        public void Show(Vector3 centre, Vector3 half, Quaternion rotation, bool valid)
        {
            root.SetActive(true);
            for (int i = 0; i < 8; i++)
                corners[i] = centre + rotation * new Vector3((i & 1) == 0 ? -half.x : half.x,
                    (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
            for (int i = 0; i < edges.Length; i++) path[i] = corners[edges[i]];
            line.startColor = line.endColor = valid ? new Color(.5f, .95f, .55f) : new Color(1f, .2f, .1f);
            line.SetPositions(path);
        }
        public void Hide() { if (root != null) root.SetActive(false); }
        public void Dispose()
        {
            if (root == null) return;
            if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
        }
    }
}
