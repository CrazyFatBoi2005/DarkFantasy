using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    [DisallowMultipleComponent]
    public sealed class SkeletonReviveHoldSource : MonoBehaviour, IHoldActionSource
    {
        [SerializeField, Min(.02f), Tooltip("Interval between preview space checks; server revalidates on start and completion.")]
        private float readinessInterval = .1f;
        private SkeletonBody body;
        private SkeletonPartView previous;
        private bool wasActive, ready;
        private float nextReadiness;

        private void Awake()
        {
            body = GetComponent<SkeletonBody>();
            HoldActionIndicator.Register(this);
        }

        public HoldActionState SampleHoldAction()
        {
            if (!body || !body.Local || !body.World || body.Blocked ||
                DarkFantasy.EventFocus.PlayerActionLocks.Blocks(body))
            { previous = null; wasActive = false; return default; }

            var part = body.World.Carried(body.BodyId);
            if (previous && wasActive && previous.Location == PartLocation.Installed &&
                previous.Target == previous.OriginalBodyId)
            {
                int id = previous.GetEntityId().GetHashCode();
                previous = null; wasActive = false;
                return new HoldActionState(id, 100, true, false, 1f, true);
            }
            bool candidate = part && part.Slot == SkeletonSlot.Skull && part.OriginalBodyId != body.BodyId &&
                body.World.Body(part.OriginalBodyId) is SkeletonBody friend && friend && friend.AshDead;
            if (!candidate) { previous = null; wasActive = false; return default; }

            if (part != previous || Time.unscaledTime >= nextReadiness)
            {
                ready = body.World.CanStartRevive(body.BodyId);
                nextReadiness = Time.unscaledTime + readinessInterval;
            }
            previous = part;
            wasActive = part.ReviveStart > 0d;
            return new HoldActionState(part.GetEntityId().GetHashCode(), 100, wasActive || ready,
                wasActive, part.ReviveProgress);
        }

        private void OnDisable() { previous = null; wasActive = false; }
    }
}
