using UnityEngine;

namespace DarkFantasy.Tests
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class SheepWanderAgent : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer wool;
        [SerializeField] private int randomSeed = 1;
        [SerializeField] private Vector2 walkingDuration = new Vector2(4, 10);
        [SerializeField] private Vector2 restingDuration = new Vector2(1.5f, 5);
        [SerializeField, Min(1)] private float turnDegreesPerSecond = 55;
        [SerializeField, Min(1)] private float arenaHalfSize = 8.5f;
        [SerializeField, Min(.1f)] private float separationDistance = 1.5f;
        private SheepWalkaroundLabControls coordinator;
        private SheepWanderAgent[] habitatFlock;
        private Vector3 habitatCenter;
        private Vector2 habitatHalfSize;
        private Rigidbody body;
        public void SetHabitat(SheepWanderAgent[] flock, Vector3 center, Vector2 halfSize, float walkingSpeed)
        {
            coordinator = null; habitatFlock = flock; habitatCenter = center;
            habitatHalfSize = new Vector2(Mathf.Max(1, halfSize.x), Mathf.Max(1, halfSize.y));
            speed = walkingSpeed * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        }
        public static bool IsInsideHabitat(Vector3 position, Vector3 center, Vector2 halfSize)
            => Mathf.Abs(position.x-center.x)<=halfSize.x && Mathf.Abs(position.z-center.z)<=halfSize.y;
        private SheepWanderAgent[] Members => coordinator != null ? coordinator.Flock : habitatFlock;
        private System.Random random;
        private Vector3 desiredDirection;
        private float timeLeft, speed = .13145f;
        private bool walking;
        public bool Walking => walking;
        public float TimeLeft => timeLeft;
        public Vector3 DesiredDirection => desiredDirection;
        public void SetCoordinator(SheepWalkaroundLabControls owner, float walkingSpeed) { coordinator = owner; speed = walkingSpeed * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)); }
        private void Awake()
        {
            body = GetComponent<Rigidbody>(); random = new System.Random(randomSeed ^ System.Environment.TickCount);
            walking = random.NextDouble() > .3; timeLeft = Duration(walking ? walkingDuration : restingDuration); ChooseDirection();
            animator.applyRootMotion = false; animator.Play("Walk", 0, (float)random.NextDouble()); RefreshAnimation();
        }
        private float Duration(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
        private void ChooseDirection() { float a = (float)random.NextDouble() * Mathf.PI * 2; desiredDirection = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); }
        public void SetEyes(Material material) { if (wool != null && material != null) wool.sharedMaterial = material; }
        public void RefreshAnimation() { if (animator != null) animator.speed = walking && (coordinator == null || !coordinator.Paused) ? 1 : 0; }
        private void FixedUpdate()
        {
            if (Members == null || (coordinator != null && coordinator.Paused)) return;
            timeLeft -= Time.fixedDeltaTime;
            if (timeLeft <= 0) { walking = !walking; timeLeft = Duration(walking ? walkingDuration : restingDuration); if (walking) ChooseDirection(); }
            if (!walking) { RefreshAnimation(); return; }
            Vector3 position = body.position;
            Vector3 steering = desiredDirection;
            Vector3 center = coordinator != null ? Vector3.zero : habitatCenter;
            Vector2 halfSize = coordinator != null ? Vector2.one * arenaHalfSize : habitatHalfSize;
            Vector3 relative = position - center;
            if (Mathf.Abs(relative.x) > halfSize.x - 1) steering.x = -Mathf.Sign(relative.x) * 2;
            if (Mathf.Abs(relative.z) > halfSize.y - 1) steering.z = -Mathf.Sign(relative.z) * 2;
            foreach (var other in Members)
            {
                if (other == null || other == this) continue;
                Vector3 away = position - other.transform.position; away.y = 0;
                float distance = away.magnitude;
                if (distance > .001f && distance < separationDistance * 1.5f)
                    steering += away / distance * (1 - distance / (separationDistance * 1.5f)) * 3;
            }
            if (steering.sqrMagnitude < .001f) steering = -transform.forward;
            Quaternion rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(steering), turnDegreesPerSecond * Time.fixedDeltaTime);
            Vector3 next = position + rotation * Vector3.forward * (speed * Time.fixedDeltaTime);
            bool blocked = !IsInsideHabitat(next, center, halfSize);
            foreach (var other in Members)
            {
                if (other == null || other == this) continue;
                Vector3 delta = next - other.transform.position; delta.y = 0;
                Vector3 oldDelta = position - other.transform.position; oldDelta.y = 0;
                if (delta.sqrMagnitude < separationDistance * separationDistance && delta.sqrMagnitude < oldDelta.sqrMagnitude) { blocked = true; break; }
            }
            body.MoveRotation(rotation);
            if (!blocked) body.MovePosition(next);
            animator.speed = blocked ? 0 : 1;
        }
    }
}
