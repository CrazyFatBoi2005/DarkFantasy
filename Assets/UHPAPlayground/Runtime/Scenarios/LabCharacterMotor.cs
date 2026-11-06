using UnityEngine;
namespace UHPA.Playground
{
    public readonly struct LabMotionSample
    {
        public Vector3 Position
        {
            get;
        }
        public Vector3 Velocity
        {
            get;
        }
        public Vector3 GroundPoint { get; }
        public Vector3 GroundNormal { get; }
        public float YawRate { get; }
        public Vector3 Acceleration
        {
            get;
        }
        public bool Grounded
        {
            get;
        }
        public LabSurfaceIdentity Surface
        {
            get;
        }
        public LabMotionSample(Vector3 p, Vector3 v, Vector3 a, bool grounded, LabSurfaceIdentity surface, Vector3 groundPoint = default, Vector3 groundNormal = default, float yawRate = 0)
        {
            Position = p;
            Velocity = v;
            Acceleration = a;
            Grounded = grounded;
            Surface = surface;
            GroundPoint = groundPoint;
            GroundNormal = groundNormal.sqrMagnitude > .5f ? groundNormal : Vector3.up;
            YawRate = yawRate;
        }
    }
    [RequireComponent(typeof(CharacterController))]
    public sealed class LabCharacterMotor : MonoBehaviour
    {
        [SerializeField, Tooltip("Vertical acceleration in metres per second squared.")] private float gravity = -9.81f;
        [SerializeField, Tooltip("Small ground attachment velocity, metres per second.")] private float groundVelocity = -.3f;
        private CharacterController controller; private Vector3 previousVelocity; private float vertical;
        private void Awake()
        {
            controller = GetComponent<CharacterController>();
        }
        public void ResetMotion()
        {
            previousVelocity = Vector3.zero;
            vertical = 0;
        }
        public LabMotionSample Step(in LabMotionCommand command, float dt)
        {
            if (controller == null)
                controller = GetComponent<CharacterController>();
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                return new LabMotionSample(transform.position, Vector3.zero, Vector3.zero, controller.isGrounded, null);
            var before = transform.position;
            var forwardBefore = transform.forward;
            var oldY = vertical;
            if (controller.isGrounded && vertical < 0)
                vertical = groundVelocity;
            else
                vertical += gravity * dt;
            transform.Rotate(Vector3.up, command.YawRate * dt, Space.World);
            var horizontal = Vector3.ProjectOnPlane(command.DesiredVelocity, Vector3.up);
            if (controller.enabled)
                controller.Move(horizontal * dt + Vector3.up * ((oldY + vertical) * .5f * dt));
            var velocity = (transform.position - before) / dt;
            var acceleration = (velocity - previousVelocity) / dt;
            previousVelocity = velocity;
            LabSurfaceIdentity surface = null;
            if (UnityEngine.Physics.Raycast(transform.position + controller.center, Vector3.down, out var hit, controller.height + controller.radius, ~0, QueryTriggerInteraction.Ignore))
                surface = hit.collider.GetComponentInParent<LabSurfaceIdentity>();
            return new LabMotionSample(transform.position, velocity, acceleration, controller.isGrounded, surface,
                hit.collider != null ? hit.point : new Vector3(transform.position.x, 0, transform.position.z),
                hit.collider != null ? hit.normal : Vector3.up,
                Vector3.SignedAngle(forwardBefore, transform.forward, Vector3.up) / dt);
        }
    }
}
