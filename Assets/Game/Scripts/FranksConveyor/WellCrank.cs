using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class WellCrank : MonoBehaviour
    {
        [SerializeField, Tooltip("Visual pivot whose local X axis runs along the well shaft.")]
        private Transform pivot;
        [SerializeField, Min(1f)]
        private float degreesPerSecond = 120f;
        private Quaternion rest;
        public float Angle { get; private set; }
        public Transform VisualRoot => pivot;

        private void Awake() => Configure(pivot);

        public void Configure(Transform shaftPivot)
        {
            pivot = shaftPivot;
            if (pivot) rest = pivot.localRotation;
            Angle = 0f;
        }

        public bool CanTurn(ConveyorPlayerInteraction actor) =>
            isActiveAndEnabled && pivot && actor && !GameplayInputGate.Blocks(actor) && SkeletonBody.AllowsBodyInput(actor)
            && TryGetComponent<BoxCollider>(out var hub) && hub.enabled && !hub.isTrigger && actor.CanReach(transform, hub);

        public void TryTurn(ConveyorPlayerInteraction actor, float seconds)
        {
            if (!CanTurn(actor) || !(seconds > 0f) || float.IsInfinity(seconds)) return;
            Angle = Mathf.Repeat(Angle + degreesPerSecond * seconds, 360f);
            pivot.localRotation = rest * Quaternion.AngleAxis(Angle, Vector3.right);
        }
    }
}
