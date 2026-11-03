using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Movement lab: fixed world-space lane, independent facing turns after every pass.</summary>
    [DefaultExecutionOrder(-60)]
    [RequireComponent(typeof(CharacterController), typeof(ProceduralRig))]
    public sealed class PlatformPatrol : MonoBehaviour, ILocomotionSource
    {
        [SerializeField] private Vector3 pointA;
        [SerializeField] private Vector3 pointB;
        [SerializeField, Min(.1f)] private float walkCadence = 2.6f;
        [SerializeField, Min(1f)] private float turnDegreesPerSecond = 150f;
        private CharacterController body;
        private ProceduralRig rig;
        private ZombieRagdoll ragdoll;
        private Vector3 velocity, acceleration;
        private float vertical, yawRate;
        private Quaternion turnTarget;
        private bool goingToB = true, turning;
        public Vector3 WorldVelocity => velocity;
        public Vector3 Acceleration => acceleration;
        public float VerticalSpeed => velocity.y;
        public bool IsGrounded => body != null && body.isGrounded;
        public Vector3 GroundNormal => Vector3.up;
        public Vector3 GroundPoint => CapsuleGround.Point(transform.position, body.center,
            body.height, body.radius, body.skinWidth);
        public float LandingImpact => 0f;
        public void ConsumeLandingImpact() { }
        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => 1f;
        public float TakeoffSpeed => 3f;
        public float TerminalSpeed => -13f;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            rig = GetComponent<ProceduralRig>();
            ragdoll = GetComponent<ZombieRagdoll>();
            foreach (var manual in GetComponents<DebugMover>()) manual.enabled = false;
            foreach (var probe in GetComponents<BenchProbe>()) probe.enabled = false;
            rig.SetSource(this);
            Vector3 lane = Vector3.ProjectOnPlane(pointB - pointA, Vector3.up);
            if (lane.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(lane);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f || !body.enabled || ragdoll != null && ragdoll.Dead)
            {
                velocity = acceleration = Vector3.zero;
                yawRate = 0f;
                return;
            }
            Vector3 before = transform.position;
            float oldYaw = transform.eulerAngles.y;
            Vector3 movement = Vector3.zero;
            Vector3 target = goingToB ? pointB : pointA;
            Vector3 delta = Vector3.ProjectOnPlane(target - before, Vector3.up);
            if (turning)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, turnTarget,
                    turnDegreesPerSecond * dt);
                if (Quaternion.Angle(transform.rotation, turnTarget) < .05f) turning = false;
            }
            else if (delta.magnitude <= .025f)
            {
                goingToB = !goingToB;
                turning = true;
                turnTarget = Quaternion.AngleAxis(90f, Vector3.up) * transform.rotation;
            }
            else
            {
                float stride = rig.Metrics.IsValid ? rig.Metrics.Scaled(.7f) : .36f;
                movement = delta.normalized * Mathf.Min(delta.magnitude, stride * walkCadence * dt);
            }
            vertical = body.isGrounded ? -.5f : Mathf.Max(TerminalSpeed, vertical - 14f * dt);
            body.Move(movement + Vector3.up * (vertical * dt));
            Vector3 next = (transform.position - before) / dt;
            acceleration = Vector3.Lerp(acceleration, (next - velocity) / dt, 1f - Mathf.Exp(-dt / .08f));
            velocity = next;
            yawRate = Mathf.DeltaAngle(oldYaw, transform.eulerAngles.y) * Mathf.Deg2Rad / dt;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(pointA, pointB);
            Gizmos.DrawWireSphere(pointA, .1f);
            Gizmos.DrawWireSphere(pointB, .1f);
        }
    }
}
