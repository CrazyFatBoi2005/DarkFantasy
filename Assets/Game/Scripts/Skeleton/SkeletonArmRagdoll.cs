using System;
using UHPA.Animation;
using UHPA.Anatomy;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    /// <summary>Scale-one detached arm. Never puts physics on the animated player's bones.</summary>
    public sealed class SkeletonArmRagdoll : MonoBehaviour
    {
        [Header("Detached arm")]
        [SerializeField, Min(.01f), Tooltip("Collider radius relative to the physical segment length.")]
        private float radiusRatio = .18f;
        [SerializeField, Min(.01f), Tooltip("Minimum capsule radius in metres.")]
        private float minimumRadius = .025f;
        [SerializeField, Min(.01f), Tooltip("Fallback wrist-to-fingers length in metres.")]
        private float handLength = .15f;
        [SerializeField, Range(0, 90), Tooltip("Elbow sideways freedom around its captured pose.")]
        private float elbowSwing = 65f;
        [SerializeField, Range(0, 90), Tooltip("Wrist angular freedom around its captured pose.")]
        private float wristSwing = 40f;
        [SerializeField, Tooltip("Upper-arm, forearm and hand masses in kilograms; each is clamped above zero.")]
        private Vector3 segmentMasses = new Vector3(1.5f, 1f, .4f);
        private readonly Rigidbody[] bodies = new Rigidbody[3];
        private readonly CapsuleCollider[] shapes = new CapsuleCollider[3];
        private readonly CharacterJoint[] joints = new CharacterJoint[2];
        private Mesh detachedMesh;
        private Transform originalForearm, originalHand;
        public bool Ready => detachedMesh != null;
        public Collider[] Shapes => shapes;

        public void Capture(SkinnedMeshRenderer skin, Rigidbody upper, CapsuleCollider upperShape,
            SkeletonBody original, SkeletonBody current, SkeletonSlot slot, Transform[] originalBones)
        {
            bool left = slot == SkeletonSlot.LeftArm;
            originalForearm = ResolveBone(original.Model, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            originalHand = ResolveBone(original.Model, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var elbow = ResolveBone(current.Model, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var wrist = ResolveBone(current.Model, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (!originalForearm || !originalHand || !elbow || !wrist)
                throw new InvalidOperationException("Detached arm requires authored lower-arm and hand bindings on both skeletons.");
            if (!detachedMesh) detachedMesh = new Mesh { name = "Detached articulated arm" };
            skin.BakeMesh(detachedMesh, true);
            var toPart = transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var vertices = detachedMesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = toPart.MultiplyPoint3x4(vertices[i]);
            detachedMesh.vertices = vertices;
            var normals = detachedMesh.normals;
            var normalMatrix = toPart.inverse.transpose;
            for (int i = 0; i < normals.Length; i++) normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
            detachedMesh.normals = normals;
            var tangents = detachedMesh.tangents;
            for (int i = 0; i < tangents.Length; i++)
            {
                var direction = toPart.MultiplyVector((Vector3)tangents[i]).normalized;
                tangents[i] = new Vector4(direction.x, direction.y, direction.z, tangents[i].w);
            }
            detachedMesh.tangents = tangents;

            bodies[0] = upper; shapes[0] = upperShape;
            for (int i = 1; i < 3; i++)
            {
                if (bodies[i]) continue;
                var bone = new GameObject(i == 1 ? "Detached forearm" : "Detached wrist");
                bone.transform.SetParent(transform, false);
                bodies[i] = bone.AddComponent<Rigidbody>();
                bodies[i].isKinematic = true;
                shapes[i] = bone.AddComponent<CapsuleCollider>(); shapes[i].enabled = false;
                joints[i - 1] = bone.AddComponent<CharacterJoint>();
            }
            SetState(false, false, Vector3.zero);
            bodies[1].transform.SetPositionAndRotation(elbow.position, elbow.rotation);
            bodies[2].transform.SetPositionAndRotation(wrist.position, wrist.rotation);
            var fingertip = ResolveBone(current.Model, left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
            Vector3 handEnd = fingertip ? fingertip.position : wrist.position + (wrist.position - elbow.position).normalized * handLength;
            Vector3[] ends = { elbow.position, wrist.position, handEnd };
            for (int i = 0; i < 3; i++)
            {
                var body = bodies[i]; body.mass = Mathf.Max(.01f, segmentMasses[i]);
                body.linearDamping = upper.linearDamping; body.angularDamping = upper.angularDamping;
                body.maxLinearVelocity = upper.maxLinearVelocity; body.maxAngularVelocity = upper.maxAngularVelocity;
                body.maxDepenetrationVelocity = upper.maxDepenetrationVelocity;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.solverIterations = 12; body.solverVelocityIterations = 4;
                ConfigureCapsule(shapes[i], ends[i]);
                if (i == 0) continue;
                var joint = joints[i - 1];
                joint.connectedBody = null;
                joint.connectedBody = bodies[i - 1];
                joint.autoConfigureConnectedAnchor = false; joint.anchor = Vector3.zero;
                joint.connectedAnchor = bodies[i - 1].transform.InverseTransformPoint(body.position);
                Vector3 axis = body.transform.InverseTransformPoint(ends[i]).normalized;
                if (axis.sqrMagnitude < .5f) axis = Vector3.right;
                joint.axis = axis;
                joint.swingAxis = Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis, Vector3.up)) < .9f ? Vector3.up : Vector3.forward).normalized;
                joint.enableCollision = false; joint.enablePreprocessing = false; joint.enableProjection = true;
                joint.projectionDistance = .02f; joint.projectionAngle = 10f;
                joint.lowTwistLimit = new SoftJointLimit { limit = -20f };
                joint.highTwistLimit = new SoftJointLimit { limit = 20f };
                float swing = i == 1 ? elbowSwing : wristSwing;
                joint.swing1Limit = new SoftJointLimit { limit = swing };
                joint.swing2Limit = new SoftJointLimit { limit = i == 1 ? 10f : swing };
            }

            var weights = skin.sharedMesh.boneWeights;
            var sourceBones = originalBones;
            for (int i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                weights[i] = RemapWeight(w, Segment(sourceBones[w.boneIndex0]), Segment(sourceBones[w.boneIndex1]),
                    Segment(sourceBones[w.boneIndex2]), Segment(sourceBones[w.boneIndex3]));
            }
            detachedMesh.boneWeights = weights;
            var bones = new[] { transform, bodies[1].transform, bodies[2].transform };
            var bindposes = new Matrix4x4[3];
            for (int i = 0; i < 3; i++) bindposes[i] = bones[i].worldToLocalMatrix * transform.localToWorldMatrix;
            detachedMesh.bindposes = bindposes;
            detachedMesh.RecalculateBounds();
            skin.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            skin.transform.localScale = Vector3.one;
            skin.sharedMesh = detachedMesh; skin.bones = bones; skin.rootBone = transform;
            var bounds = detachedMesh.bounds; bounds.Expand(2f); skin.localBounds = bounds;
            skin.enabled = true;
        }

        public static Transform ResolveBone(Animator model, HumanBodyBones bone)
        {
            if (!model) return null;
            // UHPA intentionally detaches the humanoid Avatar while its generic graph owns the pose.
            // Resolve the same authored rig paths rather than temporarily changing animation ownership.
            var procedural = model.GetComponent<UHPACharacter>();
            var definition = procedural && procedural.RigData != null ? procedural.RigData.Definition : null;
            var mapped = ResolveAuthoredBone(model.transform, definition, bone);
            if (mapped) return mapped;
            return model.avatar && model.avatar.isHuman && model.avatar.isValid ? model.GetBoneTransform(bone) : null;
        }
        public static Transform ResolveAuthoredBone(Transform root, RigDefinition definition, HumanBodyBones bone)
        {
            if (!root || !definition || !Enum.TryParse<BoneRole>(bone.ToString(), out var role)) return null;
            foreach (var mapping in definition.Bones)
                if (mapping.Role == role) return root.Find(mapping.Path);
            return null;
        }

        public static BoneWeight RemapWeight(BoneWeight source, int a, int b, int c, int d)
        {
            Vector3 weights = Vector3.zero;
            weights[a] += source.weight0; weights[b] += source.weight1;
            weights[c] += source.weight2; weights[d] += source.weight3;
            float sum = weights.x + weights.y + weights.z;
            weights = sum > 0f ? weights / sum : Vector3.right;
            float first = weights.x, second = weights.y, third = weights.z;
            int firstBone = 0, secondBone = 1, thirdBone = 2;
            if (first < second) { (first, second) = (second, first); (firstBone, secondBone) = (secondBone, firstBone); }
            if (second < third) { (second, third) = (third, second); (secondBone, thirdBone) = (thirdBone, secondBone); }
            if (first < second) { (first, second) = (second, first); (firstBone, secondBone) = (secondBone, firstBone); }
            return new BoneWeight { boneIndex0 = firstBone, boneIndex1 = secondBone, boneIndex2 = thirdBone,
                weight0 = first, weight1 = second, weight2 = third };
        }
        private int Segment(Transform bone) => bone && (bone == originalHand || bone.IsChildOf(originalHand)) ? 2
            : bone && (bone == originalForearm || bone.IsChildOf(originalForearm)) ? 1 : 0;
        public Transform EquipmentParent(Transform originalBone) => bodies[Segment(originalBone)].transform;
        private void ConfigureCapsule(CapsuleCollider shape, Vector3 end)
        {
            Vector3 delta = shape.transform.InverseTransformPoint(end);
            float length = Mathf.Max(delta.magnitude, minimumRadius * 2f);
            shape.center = delta * .5f;
            shape.radius = Mathf.Max(minimumRadius, length * radiusRatio);
            shape.height = Mathf.Max(length, shape.radius * 2f);
            Vector3 axis = new Vector3(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z));
            shape.direction = axis.x > axis.y && axis.x > axis.z ? 0 : axis.y > axis.z ? 1 : 2;
        }
        public void SetState(bool dynamic, bool visibleCollision, Vector3 velocity)
        {
            for (int i = 0; i < 3; i++)
            {
                if (!bodies[i]) continue;
                bodies[i].isKinematic = !dynamic;
                if (dynamic) { bodies[i].linearVelocity = velocity; bodies[i].angularVelocity = Vector3.zero; }
                shapes[i].enabled = visibleCollision;
            }
            // Ignore even the non-adjacent upper-arm/hand pair while folded.
            for (int i = 0; i < 3; i++)
                for (int j = i + 1; j < 3; j++)
                    if (shapes[i] && shapes[j]) Physics.IgnoreCollision(shapes[i], shapes[j], true);
        }
        public void WritePose(ref SkeletonPartSnapshot value)
        {
            if (!Ready) return;
            value.ForearmPosition = bodies[1].transform.localPosition; value.ForearmRotation = bodies[1].transform.localRotation;
            value.HandPosition = bodies[2].transform.localPosition; value.HandRotation = bodies[2].transform.localRotation;
        }
        public void ReadPose(SkeletonPartSnapshot value)
        {
            if (!Ready) return;
            bodies[1].transform.SetLocalPositionAndRotation(value.ForearmPosition, value.ForearmRotation);
            bodies[2].transform.SetLocalPositionAndRotation(value.HandPosition, value.HandRotation);
        }
        public void Teleport(Vector3 destination)
        {
            Vector3 offset = destination - transform.position;
            Vector3 elbow = bodies[1].position + offset, wrist = bodies[2].position + offset;
            transform.position = destination; bodies[0].position = destination;
            bodies[1].position = elbow; bodies[2].position = wrist;
            foreach (var body in bodies) if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        private void OnDestroy() { if (detachedMesh) Destroy(detachedMesh); }
    }
}
