using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    public partial class PlayerRagdoll
    {
        private Rigidbody captureGrip;
        private Rigidbody captureTorso;
        private Transform captureParent;
        private Animator captureModel;
        private Vector3 captureGripLocal, captureTarget;
        private Quaternion captureRestRotation, captureTargetRotation;
        private bool captureRigWasEnabled, captureModelWasEnabled, captureCapsuleWasEnabled;
        private Vector2[] captureDamping;
        private readonly List<(Collider first, Collider second)> captureIgnored = new();

        internal bool CaptureDragActive => captureGrip;
        internal Vector3 CaptureGripPosition => captureTorso.transform.TransformPoint(captureGripLocal);

        internal bool BeginCaptureDrag(Vector3 shoulder, Animator model, Transform captor)
        {
            if (!isActiveAndEnabled || Dead || CaptureDragActive || !CanRagdoll) return false;
            // The head joint already identifies the chest paired with the current Watcher rig.
            int headIndex = visualBones.IndexOf(head);
            if (headIndex < 0 || headIndex >= physicsBones.Count || !physicsBones[headIndex]
                || !physicsBones[headIndex].TryGetComponent<CharacterJoint>(out var neck) || !neck.connectedBody)
                return false;

            captureTorso = neck.connectedBody;
            captureModel = model;
            captureModelWasEnabled = captureModel && captureModel.enabled;
            captureRigWasEnabled = rig && rig.enabled;
            captureCapsuleWasEnabled = capsule && capsule.enabled;

            CaptureLivingPose();
            // A simulated bone must not inherit the scripted movement of the gameplay capsule.
            captureParent = physicsRoot.transform.parent;
            physicsRoot.transform.SetParent(null, true);
            SeedPhysicsPose();
            if (rig) rig.enabled = false;
            if (captureModel) captureModel.enabled = false;
            if (capsule) capsule.enabled = false;
            if (livingHead) livingHead.enabled = false;

            var grip = new GameObject("Capture shoulder grip");
            grip.transform.SetParent(physicsRoot.transform, false);
            captureRestRotation = captureTargetRotation = captureTorso.rotation;
            grip.transform.SetPositionAndRotation(shoulder, captureRestRotation);
            captureGrip = grip.AddComponent<Rigidbody>();
            captureGrip.isKinematic = true;
            captureGrip.useGravity = false;
            captureTarget = shoulder;
            captureGripLocal = captureTorso.transform.InverseTransformPoint(shoulder);
            var joint = grip.AddComponent<ConfigurableJoint>();
            joint.connectedBody = captureTorso;
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedAnchor = captureGripLocal;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            // Keep the held chest from rolling over the gripping hand. The other joints still hang and collide.
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = new JointDrive { positionSpring = 310f, positionDamper = 45f, maximumForce = 430f };

            physicsRoot.SetActive(true);
            var shapes = physicsRoot.GetComponentsInChildren<Collider>();
            var captorShapes = captor.GetComponentsInChildren<Collider>();
            foreach (var shape in shapes) shape.enabled = true;
            for (int i = 0; i < shapes.Length; i++)
            {
                for (int j = i + 1; j < shapes.Length; j++)
                    IgnoreForCapture(shapes[i], shapes[j]);
                foreach (var obstacle in captorShapes)
                    if (obstacle && obstacle.enabled) IgnoreForCapture(shapes[i], obstacle);
            }
            if (captureDamping == null || captureDamping.Length != physicsBones.Count)
                captureDamping = new Vector2[physicsBones.Count];
            for (int i = 0; i < physicsBones.Count; i++)
            {
                Rigidbody bone = physicsBones[i];
                if (!bone) continue;
                captureDamping[i] = new Vector2(bone.linearDamping, bone.angularDamping);
                bone.linearDamping = 2.4f;
                bone.angularDamping = bone == captureTorso ? 6f : 3.3f;
                bone.isKinematic = false;
                bone.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                bone.maxDepenetrationVelocity = 2.5f;
            }
            return true;
        }

        private void IgnoreForCapture(Collider first, Collider second)
        {
            if (Physics.GetIgnoreCollision(first, second)) return;
            Physics.IgnoreCollision(first, second, true);
            captureIgnored.Add((first, second));
        }

        internal void DriveCaptureDrag(Vector3 shoulder, Quaternion lean)
        {
            if (!CaptureDragActive) return;
            captureTarget = shoulder;
            captureTargetRotation = lean * captureRestRotation;
            CopyPhysicsPose();
        }

        internal bool CaptureClearedWindow(Transform opening, float clearance)
        {
            if (!CaptureDragActive) return false;
            foreach (Rigidbody bone in physicsBones)
            {
                if (!bone) continue;
                if (opening.InverseTransformPoint(bone.position).x > -clearance) return false;
            }
            return true;
        }

        private void FixedUpdate()
        {
            if (!captureGrip) return;
            captureGrip.MovePosition(captureTarget);
            captureGrip.MoveRotation(captureTargetRotation);
            // The window can lever an unrestrained leg upward. Add resistance only when the lower body
            // reaches the shoulder, so it trails the grip instead of tumbling over it.
            float shoulderHeight = captureGrip.position.y - .11f;
            foreach (var bone in physicsBones)
            {
                if (!bone || bone.transform.IsChildOf(captureTorso.transform)) continue;
                float aboveGrip = bone.position.y - shoulderHeight;
                if (aboveGrip > 0f)
                    bone.AddForce(Vector3.down * (aboveGrip * 120f + Mathf.Max(0f, bone.linearVelocity.y) * 12f),
                        ForceMode.Acceleration);
            }
        }

        internal void EndCaptureDrag()
        {
            if (!captureGrip) return;
            foreach (var pair in captureIgnored)
                if (pair.first && pair.second && pair.first.gameObject.activeInHierarchy && pair.second.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(pair.first, pair.second, false);
            captureIgnored.Clear();
            physicsRoot.SetActive(false);
            Destroy(captureGrip.gameObject);
            captureGrip = captureTorso = null;
            for (int i = 0; i < physicsBones.Count; i++)
            {
                Rigidbody bone = physicsBones[i];
                if (!bone) continue;
                bone.linearDamping = captureDamping[i].x;
                bone.angularDamping = captureDamping[i].y;
                bone.collisionDetectionMode = CollisionDetectionMode.Discrete;
                bone.isKinematic = true;
            }
            physicsRoot.transform.SetParent(captureParent, true);
            for (int i = 0; i < snapshotBones.Length; i++)
                if (snapshotBones[i]) snapshotBones[i].SetLocalPositionAndRotation(snapshotPositions[i], snapshotRotations[i]);
            if (captureModel) captureModel.enabled = captureModelWasEnabled;
            if (rig) rig.enabled = captureRigWasEnabled;
            if (capsule) capsule.enabled = captureCapsuleWasEnabled;
            RefreshHeadZone();
        }

        private void SeedPhysicsPose()
        {
            for (int i = 0; i < physicsBones.Count && i < visualBones.Count; i++)
                if (physicsBones[i] && visualBones[i])
                    physicsBones[i].transform.SetPositionAndRotation(visualBones[i].position, visualBones[i].rotation);
        }

        private void CopyPhysicsPose()
        {
            for (int i = 0; i < physicsBones.Count && i < visualBones.Count; i++)
                if (physicsBones[i] && visualBones[i])
                    visualBones[i].SetPositionAndRotation(physicsBones[i].transform.position, physicsBones[i].transform.rotation);
        }
    }
}
