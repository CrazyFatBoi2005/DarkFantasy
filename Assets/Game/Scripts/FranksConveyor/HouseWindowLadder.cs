using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using DarkFantasy.Stealth;
using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HouseWindowLadder : MonoBehaviour
    {
        [SerializeField] private Vector3 foot, top, inside;
        [SerializeField] private BoxCollider upperGrip;
        [SerializeField, Min(.1f)] private float climbSpeed = 1.75f;
        [Header("Night capture")]
        [Tooltip("Rotate about the lower end so the ladder falls away from the wall.")]
        [SerializeField, Range(0f, 90f)] private float fallenAngle = 86f;
        [SerializeField, Min(1f)] private float fallingSpeed = 260f;
        [SerializeField, Min(1f)] private float raisingSpeed = 195f;
        [SerializeField, Min(.05f)] private float captureRequestInterval = .25f;
        [Tooltip("Distance below the sill at which Frank can reach the first ascending player.")]
        [SerializeField, Min(.15f)] private float grabBelowSill = 1.3f;
        [SerializeField, Min(.15f)] private float grabHorizontalReach = .6f;
        private const float MountRange = .55f, Arrival = .02f, MountTimeout = 1.5f;

        private PlayerBodyMover climber;
        private ConveyorPlayerInteraction climbingActor;
        private CharacterController body;
        private StealthTarget stance;
        private Vector3 mount;
        private float alignTime;
        private ConveyorLevel nightLevel;
        private Quaternion upright;
        private BoxCollider lowerGrip;
        private bool fallen;
        private bool fromBelow;
        private float nextCaptureRequest;

        internal bool NeedsRaising => nightLevel && fallen;
        internal Vector3 NightSheepDropPoint => transform.TransformPoint(foot + Vector3.right * .4f);
        private bool ReadyToClimb => !nightLevel || !fallen && Quaternion.Angle(transform.localRotation, upright) < .5f;

        public void Configure(Vector3 basePoint, Vector3 topPoint, Vector3 arrival, BoxCollider upperUse)
        { foot = basePoint; top = topPoint; inside = arrival; upperGrip = upperUse; }

        private void Awake() => lowerGrip = GetComponent<BoxCollider>();

        internal void BindNightCapture(ConveyorLevel level)
        {
            if (nightLevel == level) return;
            nightLevel = level;
            upright = transform.localRotation;
        }

        internal void SetNightFallen(bool value, bool snap = false)
        {
            if (!nightLevel) return;
            if (value && !fallen) Release();
            fallen = value;
            if (upperGrip) upperGrip.enabled = !fallen;
            if (snap) transform.localRotation = NightRotation;
        }

        private Quaternion NightRotation => fallen ? upright * Quaternion.Euler(0f, 0f, -fallenAngle) : upright;
        public bool CanUse(ConveyorPlayerInteraction actor) => NeedsRaising ? CanRaise(actor) : CanClimb(actor);

        private bool CanRaise(ConveyorPlayerInteraction actor) => isActiveAndEnabled && actor && lowerGrip &&
            !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(actor) && SkeletonBody.AllowsBodyInput(actor)
            && CanReachFallenGrip(actor);

        private bool CanReachFallenGrip(ConveyorPlayerInteraction actor) =>
            Vector3.Dot(actor.transform.position - transform.position, transform.parent ? transform.parent.up : Vector3.up) < MountRange
            && actor.CanReach(transform, lowerGrip);

        internal bool CanRaiseForNightCapture(ConveyorPlayerInteraction actor) => fallen && CanRaise(actor);
        internal bool CanStartNightCapture(ConveyorPlayerInteraction actor) =>
            isActiveAndEnabled && actor && ReadyToClimb && InNightCaptureRange(actor.transform.position, slack: .1f)
            && !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(actor) && SkeletonBody.AllowsBodyInput(actor);

        private bool InNightCaptureRange(Vector3 position, float slack = 0f) =>
            IsWithinCaptureReach(position, transform.TransformPoint(top), grabBelowSill, grabHorizontalReach, slack);

        public static bool IsWithinCaptureReach(Vector3 position, Vector3 sill, float depth, float horizontalReach, float slack)
        {
            Vector3 offset = position - sill;
            return offset.y >= -depth - slack && offset.y <= slack
                && offset.x * offset.x + offset.z * offset.z <= horizontalReach * horizontalReach;
        }

        public bool CanClimb(ConveyorPlayerInteraction actor) =>
            isActiveAndEnabled && ReadyToClimb && actor && !climber &&
            (!nightLevel || !nightLevel.NightWindowPullInProgress) &&
            (!actor.TryGetComponent<ItemHands>(out var hands) || !hands.Held
                || nightLevel && nightLevel.AllowsNightLadderHeldItem && hands.Held.HandCount == 1) &&
            actor.TryGetComponent<PlayerBodyMover>(out var mover) && mover.isActiveAndEnabled &&
            !mover.ExternalMotion && CanReachEnd(actor, AtUpperEnd(actor));

        private bool AtUpperEnd(ConveyorPlayerInteraction actor) =>
            actor.transform.position.y > transform.TransformPoint(foot).y + (top.y - foot.y) * .5f;

        private bool CanReachEnd(ConveyorPlayerInteraction actor, bool upper)
        {
            var end = transform.TransformPoint(upper ? inside : foot);
            var grip = upper ? upperGrip : lowerGrip ? lowerGrip : GetComponent<BoxCollider>();
            return grip && Mathf.Abs(actor.transform.position.y - end.y) < MountRange && actor.CanReach(transform, grip);
        }

        public void Use(ConveyorPlayerInteraction actor)
        {
            if (NeedsRaising)
            {
                if (CanRaise(actor)) nightLevel.RequestNightLadderRaise(actor);
                return;
            }
            Climb(actor);
        }

        public void Climb(ConveyorPlayerInteraction actor)
        {
            if (!CanClimb(actor) || !actor.TryGetComponent(out body) || !body.enabled) return;
            climber = actor.GetComponent<PlayerBodyMover>();
            climbingActor = actor;
            stance = actor.GetComponent<StealthTarget>();
            actor.Ladder = this;
            climber.ExternalMotion = true;
            climber.CancelJump();
            fromBelow = !AtUpperEnd(actor);
            nextCaptureRequest = 0f;
            mount = transform.TransformPoint(fromBelow ? foot : inside);
            // Slide into line before lifting the feet, including when mounting from the room side.
            mount.y = actor.transform.position.y;
            alignTime = MountTimeout;
        }

        private void LateUpdate()
        {
            if (nightLevel)
                transform.localRotation = Quaternion.RotateTowards(transform.localRotation, NightRotation,
                    (fallen ? fallingSpeed : raisingSpeed) * Time.deltaTime);
            if (!climber || !body || !body.enabled || !climber.isActiveAndEnabled || !SkeletonBody.AllowsBodyInput(climber))
            { Release(); return; }
            if (GameplayInputGate.Blocks(climber) || !GameplayCursor.Locked) return;
            var position = body.transform.position;
            Vector3 head = transform.TransformPoint(top);
            Vector3 upperEnd = transform.TransformPoint(inside);
            upperEnd.y = head.y;
            bool acrossSill = Vector3.Dot(position - head, upperEnd - head) >
                Arrival * Vector3.Distance(upperEnd, head);
            if (stance) stance.TraversalCrawl = position.y >= head.y-.30f || acrossSill &&
                position.y > transform.TransformPoint(foot).y+(top.y-foot.y)*.5f;
            var step = climbSpeed * Time.deltaTime;
            if (alignTime > 0f)
            {
                body.Move(Vector3.ClampMagnitude(mount - position, step));
                if ((mount - body.transform.position).sqrMagnitude <= Arrival * Arrival) alignTime = 0f;
                else if ((alignTime -= Time.deltaTime) <= 0f) Release();
                return;
            }

            float direction = climber.MoveInput.y;
            if (Mathf.Abs(direction) < .01f) return;
            if (direction > 0f && fromBelow && nightLevel && nightLevel.ShouldCaptureAtLadder
                && InNightCaptureRange(position))
            {
                if (Time.unscaledTime >= nextCaptureRequest)
                {
                    nextCaptureRequest = Time.unscaledTime + captureRequestInterval;
                    nightLevel.RequestNightLadderCapture(climbingActor);
                }
                return;
            }
            Vector3 lowerEnd = transform.TransformPoint(foot);
            bool belowSill = position.y < head.y - Arrival;
            Vector3 target;
            if (direction > 0f) target = belowSill && !acrossSill ? head : upperEnd;
            else if (acrossSill) target = belowSill ? upperEnd : head;
            else target = lowerEnd;
            // Let the existing crawl system lower the capsule and the rig before moving under the lintel.
            if (stance && target != lowerEnd && !belowSill && !stance.SneakRequested) return;
            body.Move(Vector3.ClampMagnitude(target - position, step * Mathf.Abs(direction)));
            if ((direction > 0f ? target == upperEnd : target == lowerEnd) &&
                (target - body.transform.position).sqrMagnitude <= Arrival * Arrival) Release();
        }

        internal void DetachForNightCapture(Transform captive)
        {
            if (climbingActor && climbingActor.transform == captive) Release();
        }

        private void OnDisable() => Release();

        private void Release()
        {
            if (climber)
            {
                if (climber.TryGetComponent<ConveyorPlayerInteraction>(out var actor)) actor.Ladder = null;
                climber.ExternalMotion = false;
                climber.ResetMotionAfterRecovery();
            }
            if (stance) stance.TraversalCrawl = false;
            stance = null;
            climber = null;
            climbingActor = null;
            body = null;
        }
    }
}
