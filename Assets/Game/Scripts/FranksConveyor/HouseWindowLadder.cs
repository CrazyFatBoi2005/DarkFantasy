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
        [Tooltip("Horizontal impulse above the centre of mass starts the fall away from the house.")]
        [SerializeField, Min(.1f)] private float fallImpulse = 12f;
        [SerializeField, Min(.1f)] private float fallMass = 15f;
        [SerializeField, Min(1f)] private float raisingSpeed = 195f;
        [SerializeField, Min(.05f)] private float captureRequestInterval = .25f;
        [Tooltip("Distance below the sill at which Frank can reach the first ascending player.")]
        [SerializeField, Min(.15f)] private float grabBelowSill = .76f;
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
        private Vector3 uprightPosition;
        private BoxCollider lowerGrip, fallingShape;
        private Rigidbody fallBody;
        private bool fallen, landed;
        private double fallStarted;
        private bool fromBelow;
        private float nextCaptureRequest;

        internal bool NeedsRaising => nightLevel && fallen;
        internal bool NightFallLanded => fallen && landed;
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
            uprightPosition = transform.localPosition;
            if (!TryGetComponent(out fallBody)) fallBody = gameObject.AddComponent<Rigidbody>();
            fallBody.mass = fallMass;
            fallBody.isKinematic = true;
            fallBody.useGravity = false;
            fallBody.interpolation = RigidbodyInterpolation.Interpolate;
            fallBody.angularDamping = .4f;

            float height = top.y + (upperGrip ? upperGrip.size.y : .68f);
            fallingShape = gameObject.AddComponent<BoxCollider>();
            fallingShape.size = new Vector3(.16f, height - .05f, lowerGrip.size.z);
            fallingShape.center = Vector3.up * ((height + .05f) * .5f);
            fallingShape.enabled = false;

        }

        internal void SetNightFallen(bool value, double started = 0, bool snap = false)
        {
            if (!nightLevel) return;
            if (value != fallen)
            {
                fallen = value;
                landed = false;
                fallStarted = started;
                if (value)
                {
                    Release();
                    lowerGrip.enabled = false;
                    fallingShape.enabled = true;
                    if (nightLevel.NightLadderAuthority)
                    {
                        fallBody.isKinematic = false;
                        fallBody.useGravity = true;
                        fallBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                        Vector3 outward = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
                        Physics.SyncTransforms();
                        fallBody.AddForceAtPosition(outward * fallImpulse, transform.TransformPoint(Vector3.up * (top.y * .9f)),
                            ForceMode.Impulse);
                        PublishFall();
                    }
                }
                else
                    StopFall();
                if (upperGrip) upperGrip.enabled = !value;
            }
            if (snap && !fallen)
            {
                fallBody.position = transform.parent ? transform.parent.TransformPoint(uprightPosition) : uprightPosition;
                fallBody.rotation = transform.parent ? transform.parent.rotation * upright : upright;
                transform.SetLocalPositionAndRotation(uprightPosition, upright);
            }
        }

        private void StopFall()
        {
            if (!fallBody.isKinematic)
            {
                fallBody.linearVelocity = Vector3.zero;
                fallBody.angularVelocity = Vector3.zero;
            }
            fallBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            fallBody.isKinematic = true;
            fallBody.useGravity = false;
            fallingShape.enabled = false;
            lowerGrip.enabled = true;
        }

        private void FixedUpdate()
        {
            if (!nightLevel || !fallen || landed || !nightLevel.NightLadderAuthority) return;
            float angle = Vector3.Angle(fallBody.rotation * Vector3.up, transform.parent ? transform.parent.up : Vector3.up);
            bool stopped = fallBody.IsSleeping() ||
                fallBody.angularVelocity.sqrMagnitude < .25f && fallBody.linearVelocity.sqrMagnitude < .16f;
            if (angle > 68f && stopped)
            {
                fallBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                fallBody.isKinematic = true;
                MarkLanded();
            }
            PublishFall();
        }

        private void PublishFall() =>
            nightLevel.PublishNightLadder(new FarmSheepRound.NightLadderPose
            {
                Started = fallStarted, Position = fallBody.position, Rotation = fallBody.rotation, Landed = landed,
            });

        private void PresentLadder()
        {
            if (!nightLevel || !fallBody) return;
            if (fallen)
            {
                if (!nightLevel.NightLadderAuthority && nightLevel.TryReadNightLadder(fallStarted, out var snapshot))
                {
                    float blend = 1f - Mathf.Exp(-20f * Time.deltaTime);
                    transform.SetPositionAndRotation(Vector3.Lerp(transform.position, snapshot.Position, blend),
                        Quaternion.Slerp(transform.rotation, snapshot.Rotation, blend));
                    if (!landed && snapshot.Landed && Quaternion.Angle(transform.rotation, snapshot.Rotation) < 9f)
                        MarkLanded();
                }
                return;
            }

            transform.localPosition = Vector3.MoveTowards(transform.localPosition, uprightPosition, Time.deltaTime * 1.5f);
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, upright, raisingSpeed * Time.deltaTime);
        }

        public bool CanUse(ConveyorPlayerInteraction actor) => NeedsRaising ? CanRaise(actor) : CanClimb(actor);

        private void MarkLanded()
        {
            landed = true;
            lowerGrip.enabled = true;
            nightLevel.PlayNightLadderContact(transform.TransformPoint(top));
        }

        private bool CanRaise(ConveyorPlayerInteraction actor) => isActiveAndEnabled && landed && actor && lowerGrip &&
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
            PresentLadder();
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
