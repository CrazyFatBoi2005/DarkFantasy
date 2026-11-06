using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Poses;
using UnityEngine;
namespace UHPA.Physics
{
    public sealed class PhysicsPoseBridge : IDisposable
    {
        private readonly RigBinding visual; private readonly GameObject root; private readonly Dictionary<BoneRole, Rigidbody> bodies; private readonly Dictionary<BoneRole, Collider[]> colliders; private readonly BoneRole[] poseOrder;
        private bool disposed;
        public bool WritingPhysicsPose
        {
            get; private set;
        }
        public IReadOnlyList<Rigidbody> Bodies
        {
            get;
        }
        public Vector3 HipsVelocity => bodies[BoneRole.Hips].linearVelocity;
        public float MaxSpeed => bodies.Values.Max(b => b.linearVelocity.magnitude);
        internal PhysicsPoseBridge(RigBinding binding, GameObject ownedRoot, Dictionary<BoneRole, Rigidbody> physical, Dictionary<BoneRole, Collider[]> volumes)
        {
            visual = binding;
            root = ownedRoot;
            bodies = physical;
            colliders = volumes;
            Bodies = physical.Values.ToList().AsReadOnly();
            poseOrder = bodies.Keys.OrderBy(r => Depth(visual[r])).ToArray();
            Stop();
        }
        public IReadOnlyList<Collider> ContactColliders(BoneRole role) => colliders.TryGetValue(role, out var value) ? value : Array.Empty<Collider>();
        public bool OwnsCollider(Collider value) => colliders.Values.Any(group => Array.IndexOf(group, value) >= 0);
        public void Enter(in BodyState state, Vector3 initialVelocity)
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(PhysicsPoseBridge));
            foreach (var pair in bodies)
            {
                pair.Value.isKinematic = true;
                pair.Value.position = visual[pair.Key].position;
                pair.Value.rotation = visual[pair.Key].rotation;
            }
            WritingPhysicsPose = true;
            UpdateAvailability(state);
            foreach (var body in bodies.Values)
            {
                body.isKinematic = false;
                body.collisionDetectionMode = body.GetComponentsInChildren<Collider>().Any(c => c.enabled)
                    ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
                body.linearVelocity = initialVelocity;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
            WritingPhysicsPose = true;
        }
        public void UpdateAvailability(in BodyState state)
        {
            foreach (var pair in colliders)
            {
                var limb = LimbFor(pair.Key);
                bool enabled = WritingPhysicsPose && (limb == LimbAvailability.None || (state.Available & limb) != 0);
                foreach (var collider in pair.Value)
                    collider.enabled = enabled;
            }
        }
        public void SyncVisualPose()
        {
            if (disposed || !WritingPhysicsPose)
                return;
            foreach (var role in poseOrder)
            {
                var t = visual[role];
                if (t == null)
                    continue;
                if (role == BoneRole.Hips)
                    t.position = bodies[role].position;
                t.rotation = bodies[role].rotation;
            }
        }
        public BodyPose CapturePose()
        {
            SyncVisualPose();
            return new BodyPose(visual);
        }
        public void Stop()
        {
            if (disposed)
                return;
            WritingPhysicsPose = false;
            foreach (var body in bodies.Values)
            {
                if (body == null)
                    continue;
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            foreach (var volume in colliders.Values)
                foreach (var collider in volume)
                    if (collider != null)
                        collider.enabled = false;
        }
        public void Dispose()
        {
            if (disposed)
                return;
            Stop();
            disposed = true;
            if (root == null)
                return;
            root.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(root);
            else
                UnityEngine.Object.DestroyImmediate(root);
        }
        private static int Depth(Transform t)
        {
            int depth = 0;
            while (t.parent != null)
            {
                depth++;
                t = t.parent;
            }
            return depth;
        }
        public static LimbAvailability LimbFor(BoneRole role)
        {
            switch (role)
            {
                case BoneRole.LeftUpperArm:
                case BoneRole.LeftLowerArm:
                case BoneRole.LeftHand:
                    return LimbAvailability.LeftArm;
                case BoneRole.RightUpperArm:
                case BoneRole.RightLowerArm:
                case BoneRole.RightHand:
                    return LimbAvailability.RightArm;
                case BoneRole.LeftUpperLeg:
                case BoneRole.LeftLowerLeg:
                case BoneRole.LeftFoot:
                    return LimbAvailability.LeftLeg;
                case BoneRole.RightUpperLeg:
                case BoneRole.RightLowerLeg:
                case BoneRole.RightFoot:
                    return LimbAvailability.RightLeg;
                default:
                    return LimbAvailability.None;
            }
        }
    }
}
