using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEngine;

namespace DarkFantasy.Frank
{
    [DefaultExecutionOrder(180), DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class FrankGrabPose : MonoBehaviour
    {
        private Transform victimShoulder, victimHead, victimModel, hunter, hunterHead;
        private Arm holdingArm, strikingArm;
        private SkeletonBody victim;
        private WatcherGrabReaction reaction;
        private WatcherFloatingSkull floatingSkull;
        private readonly CameraWallClamp eyeClamp = new();
        private Camera victimCamera;
        private IDisposable actionLock;
        private Vector3 modelPosition;
        private Quaternion modelRotation;
        private float progress;
        private bool applied;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            if (!animator.isHuman) return;
            hunterHead = animator.GetBoneTransform(HumanBodyBones.Head);
            holdingArm = new Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            strikingArm = new Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        }

        public bool CanHold(Transform member) => holdingArm.Ready && strikingArm.Ready && member.TryGetComponent<SkeletonBody>(out var body) &&
            body.Model && body.Model.transform != member && body.Socket(SkeletonSlot.RightArm);

        public void Present(Transform member, Transform facing, float phase)
        {
            if (victim && victim.AshDead) member = null;
            if (!member || !victim || victim.transform != member)
            {
                Release();
                if (!member || !CanHold(member) || !member.TryGetComponent(out victim) || victim.AshDead) return;
                victimModel = victim.Model.transform;
                reaction = victim.GetComponent<WatcherGrabReaction>();
                floatingSkull = victim.Model.GetComponent<WatcherFloatingSkull>();
                victimShoulder = victim.Socket(SkeletonSlot.RightArm);
                victimHead = victim.Socket(SkeletonSlot.Skull);
                victimCamera = victim.Local ? member.GetComponentInChildren<Camera>(true) : null;
                var gate = member.GetComponent<PlayerActionLocks>() ?? member.gameObject.AddComponent<PlayerActionLocks>();
                actionLock = gate.Acquire();
            }
            hunter = facing;
            progress = phase;
        }

        private void Update() => RestorePose();

        private void LateUpdate()
        {
            if (!victim || victim.AshDead || !hunter || !holdingArm.Ready || !victimShoulder)
            {
                if (actionLock != null) Release();
                return;
            }

            victimModel.GetLocalPositionAndRotation(out modelPosition, out modelRotation);
            applied = true;
            float align = Mathf.SmoothStep(0f, 1f, progress / .18f);
            if (reaction) reaction.Sample(victim.Model, progress, align);
            Quaternion faceHunter = Quaternion.LookRotation(-hunter.forward);
            victimModel.rotation = Quaternion.Slerp(victimModel.rotation,
                faceHunter * Quaternion.Euler(-8f * align, 0f, 9f * align) * modelRotation, align);
            // Keep the shoulder attached to the palm while the authored grab clip raises the wrist.
            Vector3 palm = holdingArm.Wrist.position + hunter.forward * .035f;
            victimModel.position += align * (palm - victimShoulder.position);

            if (victimHead && strikingArm.Ready)
            {
                // Pull the held shoulder closer without breaking the grip. The punch must reach the live skull.
                Vector3 faceOffset = hunter.forward * .12f;
                Vector3 fromFistShoulder = victimHead.position - faceOffset - strikingArm.Shoulder.position;
                Vector3 excess = fromFistShoulder - Vector3.ClampMagnitude(fromFistShoulder, strikingArm.Reach * .87f);
                float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.30f, .82f, progress));
                Vector3 heldFrom = holdingArm.Wrist.position;
                holdingArm.Aim(heldFrom - pull * excess);
                victimModel.position += holdingArm.Wrist.position - heldFrom;

                float strike = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, .94f, progress));
                strikingArm.Aim(Vector3.Lerp(strikingArm.Wrist.position, victimHead.position - faceOffset, strike));
            }

            if (victimCamera && victimCamera.isActiveAndEnabled)
                PositionFirstPersonEye(align);
        }

        private void PositionFirstPersonEye(float weight)
        {
            // Keep using the owner's gameplay camera, with its first-person culling and lens.
            Vector3 skull = victimHead ? victimHead.position : victimModel.position + Vector3.up;
            if (floatingSkull && floatingSkull.TryGetLivingPose(out var living, out _)) skull = living;
            Vector3 face = hunterHead ? hunterHead.position : hunter.position + Vector3.up * 1.3f;
            Vector3 look = face - skull;
            if (look.sqrMagnitude < .01f) look = -hunter.forward;
            var gaze = Quaternion.LookRotation(look);
            var camera = victimCamera.transform;
            Vector3 desired = Vector3.Lerp(camera.position, skull + gaze * new Vector3(0, .055f, .12f), weight);
            Vector3 eye = eyeClamp.Resolve(victim.transform, camera.position, desired, CameraWallClamp.NearPlaneRadius(victimCamera), ~0);
            camera.SetPositionAndRotation(eye, Quaternion.Slerp(camera.rotation, gaze, weight));
        }

        public void Release()
        {
            RestorePose();
            actionLock?.Dispose();
            actionLock = null;
            victim = null;
            reaction = null;
            floatingSkull = null;
            victimShoulder = null;
            victimHead = null;
            victimModel = null;
            victimCamera = null;
        }

        private void RestorePose()
        {
            if (reaction) reaction.Restore();
            if (applied && victimModel) victimModel.SetLocalPositionAndRotation(modelPosition, modelRotation);
            applied = false;
        }

        private readonly struct Arm
        {
            public readonly Transform Shoulder, Wrist;
            private readonly Transform elbow;

            public Arm(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
            {
                Shoulder = animator.GetBoneTransform(upper);
                elbow = animator.GetBoneTransform(lower);
                Wrist = animator.GetBoneTransform(hand);
            }

            public bool Ready => Shoulder && elbow && Wrist;
            public float Reach => Vector3.Distance(Shoulder.position, elbow.position) + Vector3.Distance(elbow.position, Wrist.position);

            public void Aim(Vector3 goal)
            {
                if ((goal - Wrist.position).sqrMagnitude < 1e-6f) return;
                Vector3 origin = Shoulder.position;
                Vector3 bend = elbow.position - origin;
                float upper = bend.magnitude;
                float lower = Vector3.Distance(elbow.position, Wrist.position);
                Vector3 delta = goal - origin;
                float length = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
                Vector3 axis = delta.normalized;
                Vector3 flex = Vector3.ProjectOnPlane(bend, axis).normalized;
                float along = (upper * upper + length * length - lower * lower) / (2f * length);
                Vector3 joint = origin + axis * along + flex * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
                Shoulder.rotation = Quaternion.FromToRotation(bend, joint - origin) * Shoulder.rotation;
                elbow.rotation = Quaternion.FromToRotation(Wrist.position - elbow.position, origin + axis * length - elbow.position) * elbow.rotation;
            }
        }

        private void OnDisable() => Release();
    }
}
