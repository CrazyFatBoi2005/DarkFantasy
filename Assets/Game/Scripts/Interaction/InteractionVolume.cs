using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Interaction
{
    /// <summary>A query-only hitbox. Edit its Box Collider in the prefab or a scene instance.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class InteractionVolume : MonoBehaviour
    {
        public const int QueryLayer = 2; // Ignore Raycast: ordinary physics queries do not interact with aim volumes.
        public const string ChildName = "Interaction Volume";
        [SerializeField] private Component target;
        [SerializeField] private Collider physicalCollider;
        private static readonly Dictionary<Collider, InteractionVolume> Volumes = new();
        public Component Target => target;
        public Collider PhysicalCollider => physicalCollider;
        public BoxCollider Shape => GetComponent<BoxCollider>();

        public static InteractionVolume FromHit(Collider hit)
        {
            return hit && hit.isTrigger && hit.TryGetComponent<InteractionVolume>(out var volume) && volume.PhysicalCollider
                && volume.PhysicalCollider.enabled && volume.PhysicalCollider.gameObject.activeInHierarchy ? volume : null;
        }

        public static InteractionVolume ForPhysical(Collider physical)
        {
            if (!physical) return null;
            if (Volumes.TryGetValue(physical, out var volume) && volume && volume.isActiveAndEnabled) return volume;
            var child = physical.transform.Find(ChildName);
            return child && child.TryGetComponent(out volume) && volume.PhysicalCollider == physical
                ? volume : null;
        }

        public static Collider FindPhysical(Component owner)
        {
            Collider fallback = null;
            foreach (var collider in owner.GetComponentsInChildren<Collider>(true))
            {
                if (collider.GetComponent<InteractionVolume>()) continue;
                if (!collider.isTrigger && collider.gameObject == owner.gameObject) return collider;
                if (!fallback || fallback.isTrigger && !collider.isTrigger) fallback = collider;
            }
            return fallback;
        }

        public static InteractionVolume Ensure(Component owner, Collider physical)
        {
            if (!owner || !physical) return null;
            var existing = ForPhysical(physical);
            if (existing) return existing;
            var child = new GameObject(ChildName) { layer = QueryLayer };
            child.transform.SetParent(physical.transform, false);
            var volume = child.AddComponent<InteractionVolume>();
            volume.target = owner;
            volume.physicalCollider = physical;
            var shape = volume.Shape;
            shape.isTrigger = true;
            shape.excludeLayers = ~0; // Queryable, but it must not create trigger contacts or change physics.
            Bounds bounds = LocalBounds(physical);
            shape.center = bounds.center;
            shape.size = bounds.size;
            volume.Register();
            return volume;
        }

        /// <summary>Grow a generated default in world metres; never applied to an already-authored volume.</summary>
        public void AddWorldPadding(Vector3 padding)
        {
            var scale = transform.lossyScale;
            Shape.size += new Vector3(ToLocal(padding.x, scale.x), ToLocal(padding.y, scale.y), ToLocal(padding.z, scale.z));
        }

        private static float ToLocal(float size, float scale) => size / Mathf.Max(.001f, Mathf.Abs(scale));

        private static Bounds LocalBounds(Collider physical)
        {
            if (physical is BoxCollider box) return new Bounds(box.center, box.size);
            if (physical is SphereCollider sphere) return new Bounds(sphere.center, Vector3.one * (2 * sphere.radius));
            if (physical is CharacterController controller)
                return new Bounds(controller.center, new Vector3(controller.radius * 2, controller.height, controller.radius * 2));
            if (physical is CapsuleCollider capsule)
            {
                var size = Vector3.one * (2 * capsule.radius);
                size[capsule.direction] = Mathf.Max(capsule.height, 2 * capsule.radius);
                return new Bounds(capsule.center, size);
            }
            if (physical is MeshCollider mesh && mesh.sharedMesh) return mesh.sharedMesh.bounds;
            var bounds = physical.bounds;
            var local = new Bounds(physical.transform.InverseTransformPoint(bounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 sign = new((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                local.Encapsulate(physical.transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)));
            }
            return local;
        }

        private void Register()
        {
            if (Application.isPlaying && physicalCollider && isActiveAndEnabled) Volumes[physicalCollider] = this;
        }

        private void OnEnable() => Register();
        private void OnDisable()
        {
            if (physicalCollider && Volumes.TryGetValue(physicalCollider, out var volume) && volume == this)
                Volumes.Remove(physicalCollider);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetVolumes() => Volumes.Clear();

        private void Reset() => ConfigureQueryShape();
        private void OnValidate() => ConfigureQueryShape();

        private void ConfigureQueryShape()
        {
            gameObject.layer = QueryLayer;
            var box = Shape;
            if (!box) return;
            box.isTrigger = true;
            box.excludeLayers = ~0;
        }

        private void OnDrawGizmos() => DrawVolume(new Color(.14f, .92f, .97f, .45f));
        private void OnDrawGizmosSelected() => DrawVolume(new Color(.14f, .92f, .97f, 1f));

        private void DrawVolume(Color color)
        {
            var box = Shape;
            if (!box) return;
            var matrix = Gizmos.matrix;
            var previous = Gizmos.color;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = color;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = matrix;
            Gizmos.color = previous;
        }
    }
}
