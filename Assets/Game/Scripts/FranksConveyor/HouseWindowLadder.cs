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
        private const float MountRange = .55f, Arrival = .02f, MountTimeout = 1.5f;

        private PlayerBodyMover climber;
        private CharacterController body;
        private StealthTarget stance;
        private Vector3 mount;
        private float alignTime;

        public void Configure(Vector3 basePoint, Vector3 topPoint, Vector3 arrival, BoxCollider upperUse)
        { foot = basePoint; top = topPoint; inside = arrival; upperGrip = upperUse; }

        public bool CanClimb(ConveyorPlayerInteraction actor) =>
            isActiveAndEnabled && actor && !climber &&
            (!actor.TryGetComponent<ItemHands>(out var hands) || !hands.Held) &&
            actor.TryGetComponent<PlayerBodyMover>(out var mover) && mover.isActiveAndEnabled &&
            !mover.ExternalMotion && CanReachEnd(actor, AtUpperEnd(actor));

        private bool AtUpperEnd(ConveyorPlayerInteraction actor) =>
            actor.transform.position.y > transform.TransformPoint(foot).y + (top.y - foot.y) * .5f;

        private bool CanReachEnd(ConveyorPlayerInteraction actor, bool upper)
        {
            var end = transform.TransformPoint(upper ? inside : foot);
            var grip = upper ? upperGrip : GetComponent<BoxCollider>();
            return grip && Mathf.Abs(actor.transform.position.y - end.y) < MountRange && actor.CanReach(transform, grip);
        }

        public void Climb(ConveyorPlayerInteraction actor)
        {
            if (!CanClimb(actor) || !actor.TryGetComponent(out body) || !body.enabled) return;
            climber = actor.GetComponent<PlayerBodyMover>();
            stance = actor.GetComponent<StealthTarget>();
            actor.Ladder = this;
            climber.ExternalMotion = true;
            climber.CancelJump();
            mount = transform.TransformPoint(AtUpperEnd(actor) ? inside : foot);
            // Slide into line before lifting the feet, including when mounting from the room side.
            mount.y = actor.transform.position.y;
            alignTime = MountTimeout;
        }

        private void LateUpdate()
        {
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
        }
    }
}
