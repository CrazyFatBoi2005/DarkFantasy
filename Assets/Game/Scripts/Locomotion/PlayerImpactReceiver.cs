using DarkFantasy.Net;
using DarkFantasy.Feedback;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Locomotion", sourceAssembly: "Assembly-CSharp", sourceClassName: "ZombieImpactReceiver")]
    public sealed class PlayerImpactReceiver : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float bodyPushFactor = .35f;
        [Min(0f)] [SerializeField] private float maximumPushSpeed = 6f;
        [Min(.1f)] [SerializeField] private float pushDeceleration = 12f;
        [Min(0f)] [SerializeField] private float headImpulseFactor = .35f;
        [Min(.1f)] [SerializeField] private float knockdownSeconds = 3f;
        [Tooltip("Idle offline practice target: keep grounded locomotion but never poll player input.")]
        [SerializeField] private bool idlePracticeTarget;
        private PlayerRagdoll ragdoll;
        private CharacterController controller;
        private NetPlayer net;
        private Vector3 pushVelocity;
        private Vector3 pendingPush;
        public PlayerRagdoll Ragdoll => ragdoll;
        public Vector3 PushVelocity => pushVelocity;

        private void Awake()
        {
            ragdoll = GetComponent<PlayerRagdoll>();
            controller = GetComponent<CharacterController>();
            net = GetComponent<NetPlayer>();
            if (idlePracticeTarget)
            {
                var driver = GetComponent<PlayerBodyMover>();
                if (driver != null)
                {
                    driver.Autopilot = true;
                    driver.AutoMove = Vector2.zero;
                    driver.AutoTurn = 0f;
                    driver.enabled = true;
                }
            }
        }

        public bool IsHeadContact(Vector3 point, float tolerance)
        {
            return ragdoll != null && ragdoll.GetHeadSphere(out Vector3 centre, out float radius)
                && (point - centre).sqrMagnitude <= (radius + tolerance) * (radius + tolerance);
        }

        public void ReceiveStoneHit(Vector3 velocity, Vector3 point, bool head)
        {
            if (net != null && net.IsSpawned) net.ReportStoneImpact(velocity, point, head);
            else ApplyStoneHit(velocity, head);
        }

        public void ApplyStoneHit(Vector3 velocity, bool head)
        {
            if (ragdoll == null || ragdoll.Dead) return;
            GetComponent<DarkFantasy.Map.PlayerMapView>()?.NotifyDamage();
            if (head)
            {
                if (ragdoll.KnockDown(velocity * headImpulseFactor, knockdownSeconds))
                {
                    pushVelocity = Vector3.zero;
                    pendingPush = Vector3.zero;
                    HeadImpactFeedback.PlayForLocalPlayer(gameObject);
                }
            }
            else if (net == null || !net.IsSpawned || net.IsOwner)
            {
                Vector3 planar = Vector3.ProjectOnPlane(velocity, Vector3.up);
                pushVelocity = Vector3.ClampMagnitude(pushVelocity + planar * bodyPushFactor, maximumPushSpeed);
            }
        }

        public void ApplyFrankHit(Vector3 velocity, bool heavy)
        {
            if (ragdoll == null || ragdoll.Dead) return;
            GetComponent<DarkFantasy.Map.PlayerMapView>()?.NotifyDamage();
            if (heavy)
            {
                GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.DropOrdinaryItem();
                if (ragdoll.KnockDown(velocity, 1.6f))
                    HeadImpactFeedback.PlayForLocalPlayer(gameObject);
            }
            else if (net == null || !net.IsSpawned || net.IsOwner)
                pushVelocity = Vector3.ClampMagnitude(pushVelocity + velocity, maximumPushSpeed);
        }

        private void Update()
        {
            if (ragdoll == null || ragdoll.Dead || controller == null || !controller.enabled)
            {
                pushVelocity = Vector3.zero;
                pendingPush = Vector3.zero;
                return;
            }
            if (net != null && net.IsSpawned && !net.IsOwner) return;
            if (pushVelocity.sqrMagnitude < .0001f)
            {
                pushVelocity = Vector3.zero;
                pendingPush = Vector3.zero;
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, .05f);
            // At high FPS an individual step can be below CharacterController.minMoveDistance.
            // Accumulate it instead of losing the entire push to the controller's dead zone.
            pendingPush += pushVelocity * dt;
            float minimum = Mathf.Max(.00001f, controller.minMoveDistance);
            if (pendingPush.sqrMagnitude >= minimum * minimum)
            {
                controller.Move(pendingPush);
                pendingPush = Vector3.zero;
            }
            pushVelocity = Vector3.MoveTowards(pushVelocity, Vector3.zero, pushDeceleration * dt);
        }

        private void LateUpdate() { if (ragdoll != null) ragdoll.RefreshHeadZone(); }
    }
}
