using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    // Apply after the Watcher's locomotion and lantern pose, on both network replicas.
    [DefaultExecutionOrder(510)]
    [DisallowMultipleComponent]
    public sealed class RescuedSheepCarry : MonoBehaviour
    {
        private Transform wool;
        private ConveyorLevel farm;
        private ItemHands hands;
        private Arm left, right;

        private struct Arm
        {
            public Transform shoulder, elbow, wrist;
            private Quaternion originalUpper, originalLower, posedUpper, posedLower;
            private bool applied;

            public Arm(Animator rig, bool left)
            {
                this = default;
                shoulder = CharacterBones.Resolve(rig, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                elbow = CharacterBones.Resolve(rig, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                wrist = CharacterBones.Resolve(rig, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            }

            public void Support(Vector3 target, Vector3 pole)
            {
                if (!shoulder || !elbow || !wrist) return;
                originalUpper = shoulder.localRotation;
                originalLower = elbow.localRotation;
                ItemCarryPose.SolveArm(shoulder, elbow, wrist, target, pole);
                posedUpper = shoulder.localRotation;
                posedLower = elbow.localRotation;
                applied = true;
            }

            public void Restore()
            {
                if (!applied) return;
                if (shoulder && Quaternion.Angle(shoulder.localRotation, posedUpper) < .01f) shoulder.localRotation = originalUpper;
                if (elbow && Quaternion.Angle(elbow.localRotation, posedLower) < .01f) elbow.localRotation = originalLower;
                applied = false;
            }
        }

        private void Awake()
        {
            hands = GetComponent<ItemHands>();
            var rig = GetComponent<WatcherUhpaLocomotion>()?.Model;
            if (!rig) rig = GetComponentInChildren<Animator>(true);
            if (!rig) return;
            left = new Arm(rig, true);
            right = new Arm(rig, false);
        }

        public void Carry(ConveyorLevel owner, Transform sheep)
        {
            farm = owner;
            wool = sheep;
            enabled = true;
            Place(false);
        }

        private void Update() => Restore();
        private void OnDisable() => Restore();

        private void Restore()
        {
            left.Restore();
            right.Restore();
        }

        private void LateUpdate()
        {
            if (!farm || !wool || !farm.HoldsRescuedSheep(transform, wool))
            {
                wool = null;
                enabled = false;
                return;
            }
            Place(true);
        }

        private void Place(bool poseArms)
        {
            Vector3 up = transform.up, forward = transform.forward, across = transform.right;
            Vector3 shoulders = left.shoulder && right.shoulder
                ? (left.shoulder.position + right.shoulder.position) * .5f
                : transform.TransformPoint(Vector3.up * 1.34f);
            bool occupied = hands && hands.Held;
            bool occupiedLeft = occupied && hands.UsesLeftHand;
            // With the lantern the free forearm and ribs support the animal; keep the light-hand pose intact.
            float side = occupied ? (occupiedLeft ? 1f : -1f) : 0f;
            Vector3 belly = shoulders + across * (.21f * side) + forward * .34f - up * .32f;
            Quaternion facing = transform.rotation * Quaternion.Euler(0, side > 0 ? -82f : 82f, 0);
            // The shared surface mesh has its origin at its feet and lower wool at 0.39 m.
            wool.SetPositionAndRotation(belly - facing * Vector3.Scale(Vector3.up * .39f, wool.lossyScale), facing);
            if (!poseArms) return;
            if (!occupiedLeft)
                left.Support(belly - across * (occupied ? .025f : .23f) - forward * .04f, -across - up * .55f);
            if (!occupied || occupiedLeft)
                right.Support(belly + across * (occupied ? .025f : .23f) - forward * .04f, across - up * .55f);
        }
    }
}
