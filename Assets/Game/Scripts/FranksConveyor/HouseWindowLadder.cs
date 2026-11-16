using System.Collections;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HouseWindowLadder : MonoBehaviour
    {
        [SerializeField] private Vector3 foot, top, inside;
        private PlayerBodyMover climber;

        public void Configure(Vector3 basePoint, Vector3 topPoint, Vector3 arrival)
        { foot = basePoint; top = topPoint; inside = arrival; }

        public bool CanClimb(ConveyorPlayerInteraction actor) =>
            actor && !climber && actor.TryGetComponent<PlayerBodyMover>(out var mover) &&
            mover.isActiveAndEnabled && !mover.ExternalMotion &&
            actor.CanReach(transform, GetComponent<BoxCollider>()) &&
            Mathf.Abs(actor.transform.position.y - transform.TransformPoint(foot).y) < .55f;

        public void Climb(ConveyorPlayerInteraction actor)
        {
            if (CanClimb(actor)) StartCoroutine(Traverse(actor.GetComponent<PlayerBodyMover>()));
        }

        private IEnumerator Traverse(PlayerBodyMover mover)
        {
            climber = mover;
            var body = mover.GetComponent<CharacterController>();
            mover.ExternalMotion = true;
            mover.CancelJump();
            var start = transform.TransformPoint(foot);
            start.y = mover.transform.position.y;
            foreach (var target in new[] { start, transform.TransformPoint(top), transform.TransformPoint(inside) })
            {
                float remaining = 4f;
                while (body && body.enabled &&
                       (target - body.transform.position).sqrMagnitude > .0036f && remaining > 0)
                {
                    body.Move(Vector3.ClampMagnitude(target - body.transform.position, 1.75f * Time.deltaTime));
                    remaining -= Time.deltaTime;
                    yield return null;
                }
                if (remaining <= 0 || !body || !body.enabled) break;
            }
            Release();
        }

        private void OnDisable() => Release();

        private void Release()
        {
            if (climber)
            {
                climber.ExternalMotion = false;
                climber.ResetMotionAfterRecovery();
            }
            climber = null;
        }
    }
}
