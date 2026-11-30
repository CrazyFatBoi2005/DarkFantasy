using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkArtifactCarry), typeof(ThrownStone))]
    public sealed class InspectionGlowStone : MonoBehaviour
    {
        [SerializeField] private Transform home;
        [SerializeField] private ConveyorSorting sorting;
        private HeldItem item;
        private NetworkArtifactCarry carry;
        private Rigidbody body;
        private Light glow;
        private float awaySince = -1f;
        private float flightUntil = -1f;
        private int litDelivery = -1;

        public void Configure(Transform supplySlot, ConveyorSorting cargo)
        {
            home = supplySlot;
            sorting = cargo;
        }

        private void Awake()
        {
            carry = GetComponent<NetworkArtifactCarry>();
            item = carry.Item;
            body = GetComponent<Rigidbody>();
            glow = GetComponent<Light>();
        }

        private void OnEnable()
        {
            item.Launched += OnLaunch;
            item.PickedUp += OnPickup;
        }

        private void OnDisable()
        {
            item.Launched -= OnLaunch;
            item.PickedUp -= OnPickup;
        }

        private void OnLaunch(ThrowLaunch launch, Transform owner)
        {
            flightUntil = launch.Velocity.sqrMagnitude >= 1f ? Time.time + 5f : -1f;
        }

        private void OnPickup()
        {
            flightUntil = awaySince = -1f;
            litDelivery = -1;
        }

        private void OnCollisionEnter(Collision contact)
        {
            if (!ConveyorSorting.Authority || !sorting || item.IsHeld || Time.time >= flightUntil ||
                contact.contactCount == 0 || contact.relativeVelocity.sqrMagnitude < .49f) return;
            var target = contact.collider.GetComponent<InspectionStoneTarget>();
            if (!target || target.transform.parent.gameObject != sorting.AnimalVisual(sorting.Index)) return;
            if (!sorting.TryProvokeInspectionCreature(contact.GetContact(0).point)) return;
            flightUntil = -1f;
            // A hit dissipates most of the throw. Let the stone fall and light the following
            // reaction from the floor of the cage, without moving the contact off the body.
            Vector3 rebound = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up) * .12f;
            body.linearVelocity = Vector3.ClampMagnitude(rebound, .35f) + Vector3.down * .65f;
            body.angularVelocity *= .28f;
        }

        private void LateUpdate()
        {
            if (!home || !sorting) return;
            bool away = (transform.position - home.position).sqrMagnitude > .25f;
            glow.enabled = item.IsHeld || away;
            if (!ConveyorSorting.Authority || item.IsHeld) return;
            if (!away)
            {
                awaySince = -1f;
                litDelivery = -1;
                return;
            }
            if (awaySince < 0f) awaySince = Time.time;

            // Leave a landed stone in the inspection bay for as long as the players need it.
            // Refill the shelf once its occupied carriage has left or a miss is lost on the floor.
            Vector3 delta = transform.position - sorting.IntakePosition;
            bool inCage = Mathf.Abs(delta.x) < 1.43f && Mathf.Abs(delta.z) < 1.44f &&
                delta.y > .04f && delta.y < 2.3f;
            if (inCage && sorting.Docked && sorting.Snapshot.AtInspection)
            {
                litDelivery = sorting.Index;
                return;
            }
            bool cleared = litDelivery >= 0 && (!sorting.Docked || litDelivery != sorting.Index) &&
                (!inCage || !sorting.Active);
            if (!cleared && transform.position.y >= home.position.y - 4f && Time.time - awaySince < 45f) return;

            if (carry.NetworkActive) carry.ServerRestoreCheckpointPose(new Pose(home.position, home.rotation));
            else
            {
                body.position = home.position;
                body.rotation = home.rotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                transform.SetPositionAndRotation(home.position, home.rotation);
            }
            awaySince = flightUntil = -1f;
            litDelivery = -1;
        }
    }
}
