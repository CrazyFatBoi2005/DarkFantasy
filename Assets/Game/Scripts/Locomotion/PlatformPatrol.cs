using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Movement lab: fixed world-space lane, independent facing turns after every pass.</summary>
    [DefaultExecutionOrder(-60)]
    [RequireComponent(typeof(CharacterController), typeof(ProceduralRig))]
    public sealed class PlatformPatrol : MonoBehaviour, ILocomotionSource, ILocomotionSpeeds
    {
        [SerializeField] private Vector3 pointA;
        [SerializeField] private Vector3 pointB;
        [SerializeField, Min(.1f)] private float walkCadence = 2.6f;
        [SerializeField, Min(.1f)] private float runCadence = 4.5f;
        [SerializeField, Range(.1f, 1f)] private float sneakSpeedMultiplier = .45f;
        [SerializeField, Min(1f)] private float turnDegreesPerSecond = 150f;
        [SerializeField] private bool showMarker = true;
        private GUIStyle markerStyle;
        private CharacterController body;
        private ProceduralRig rig;
        private PlayerRagdoll ragdoll;
        private DarkFantasy.Items.ItemHands items;
        private int OccupiedHands => items != null && items.Held != null ? items.Held.HandCount : 0;
        private Vector3 velocity, acceleration;
        private float vertical, yawRate, movementSpeed;
        private int completedPasses;
        private float StrideLength => rig != null && rig.Metrics.IsValid ? rig.Metrics.Scaled(.7f) : .36f;
        private DarkFantasy.Stealth.CrawlCapsule posture;
        public bool WantsToCrawl => ResolveGait(completedPasses) == 0 && DarkFantasy.Stealth.StealthTarget.CanCrawl(OccupiedHands);
        public bool Sneaking => posture != null ? posture.IsLowered : WantsToCrawl;
        public static int ResolveGait(int passes) => ((passes % 3) + 3) % 3;
        public float WalkSpeed => StrideLength * walkCadence;
        public float SprintSpeed => StrideLength * Mathf.Max(walkCadence + .1f, runCadence);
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
            items = GetComponent<DarkFantasy.Items.ItemHands>();
            body = GetComponent<CharacterController>();
            posture = GetComponent<DarkFantasy.Stealth.CrawlCapsule>();
            if(posture == null) posture = gameObject.AddComponent<DarkFantasy.Stealth.CrawlCapsule>();
            rig = GetComponent<ProceduralRig>();
            ragdoll = GetComponent<PlayerRagdoll>();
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
                completedPasses++;
                movementSpeed = 0f;
                goingToB = !goingToB;
                turning = true;
                turnTarget = Quaternion.AngleAxis(90f, Vector3.up) * transform.rotation;
            }
            else
            {
                int gait = ResolveGait(completedPasses);
                float desiredSpeed = Sneaking ? WalkSpeed * sneakSpeedMultiplier
                    * DarkFantasy.Stealth.StealthTarget.CrawlSpeedFactor(OccupiedHands, .65f)
                    : gait == 1 ? WalkSpeed : SprintSpeed;
                movementSpeed = Mathf.MoveTowards(movementSpeed, desiredSpeed, StrideLength * 12f * dt);
                movement = delta.normalized * Mathf.Min(delta.magnitude, movementSpeed * dt);
            }
            vertical = body.isGrounded ? -.5f : Mathf.Max(TerminalSpeed, vertical - 14f * dt);
            body.Move(movement + Vector3.up * (vertical * dt));
            Vector3 next = (transform.position - before) / dt;
            acceleration = Vector3.Lerp(acceleration, (next - velocity) / dt, 1f - Mathf.Exp(-dt / .08f));
            velocity = next;
            yawRate = Mathf.DeltaAngle(oldYaw, transform.eulerAngles.y) * Mathf.Deg2Rad / dt;
        }

        private void OnGUI()
        {
            if (!showMarker || Event.current.type != EventType.Repaint) return;
            Camera view = Camera.main;
            if (!DarkFantasy.Rendering.GameplayView.IsGameplayView(view)) return;
            float height = rig != null && rig.Metrics.IsValid ? rig.Metrics.Height : 1.7f;
            Vector3 screen = view.WorldToViewportPoint(transform.position + Vector3.up * (height + .15f));
            if (screen.z <= 0f || screen.x < 0f || screen.x > 1f || screen.y < 0f || screen.y > 1f) return;
            if (markerStyle == null) markerStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
            float scale = Mathf.Max(1f, Screen.height / 900f);
            markerStyle.fontSize = Mathf.RoundToInt(14f * scale);
            string label = turning ? "ПОВОРОТ 90°" : Sneaking ? "ПОЛЗЁТ"
                : ResolveGait(completedPasses) == 2 ? "БЕГ" : "ШАГ";
            GUI.Label(new Rect(screen.x * Screen.width - 76f * scale,
                (1f - screen.y) * Screen.height - 30f * scale, 152f * scale, 28f * scale), label, markerStyle);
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
