using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Map
{
    // Apply after locomotion, carry and throw have produced their arm pose for this frame.
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    public sealed class MapPingGesture : MonoBehaviour
    {
        [Header("Left hand point")]
        [SerializeField, Min(.01f)] private float extendSeconds = .16f;
        [SerializeField, Min(0f)] private float holdSeconds = .38f;
        [SerializeField, Min(.01f)] private float recoverSeconds = .24f;
        [SerializeField, Range(.8f, .99f)] private float armExtension = .96f;

        private Animator animator;
        private Transform upper;
        private Transform lower;
        private Transform hand;
        private Transform index;
        private ItemHands items;
        private ItemThrowMotion throwMotion;
        private ZombieRagdoll ragdoll;
        private ProceduralRig rig;
        private Vector3 target;
        private float elapsed;
        private bool playing;
        public bool ControlsArmPose => playing;

        private Quaternion upperBase, lowerBase, handBase;
        private Quaternion upperWritten, lowerWritten, handWritten;
        private bool applied;

        public static void Play(Transform playerRoot, Vector3 worldTarget)
        {
            if (!playerRoot || !float.IsFinite(worldTarget.x) ||
                !float.IsFinite(worldTarget.y) || !float.IsFinite(worldTarget.z)) return;
            // An older ping echo must not interrupt the owner's newer map-open input.
            if (playerRoot.TryGetComponent<PlayerMapView>(out var map) && map.IsOpen) return;
            if (!playerRoot.TryGetComponent(out MapPingGesture gesture))
            {
                Animator model = null;
                foreach (var candidate in playerRoot.GetComponentsInChildren<Animator>())
                    if (candidate.isHuman && candidate.avatar && candidate.avatar.isValid)
                    { model = candidate; break; }
                if (!model) return;
                gesture = playerRoot.gameObject.AddComponent<MapPingGesture>();
                gesture.Bind(model);
            }
            if (!gesture.upper || !gesture.lower || !gesture.hand || gesture.LeftArmOccupied()) return;
            gesture.target = worldTarget;
            if (!gesture.playing) gesture.elapsed = 0f;
            else gesture.elapsed = Mathf.Min(gesture.elapsed, gesture.extendSeconds);
            gesture.playing = true;
        }

        private void Bind(Animator model)
        {
            animator = model;
            if (model)
            {
                upper = model.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                lower = model.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                hand = model.GetBoneTransform(HumanBodyBones.LeftHand);
                index = model.GetBoneTransform(HumanBodyBones.LeftIndexDistal);
            }
            items = GetComponent<ItemHands>();
            throwMotion = GetComponent<ItemThrowMotion>();
            ragdoll = GetComponent<ZombieRagdoll>();
            rig = GetComponentInChildren<ProceduralRig>();
        }

        private bool LeftArmOccupied()
        {
            return (ragdoll && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) ||
                (rig && rig.CrawlWeight > .1f) ||
                (items && items.Held && items.Held.HandCount == 2) ||
                (throwMotion && throwMotion.ControlsArmPose);
        }

        private void Update() => RemovePose();
        private void OnDisable()
        {
            RemovePose();
            StopGesture();
        }

        private void LateUpdate()
        {
            if (!playing) return;
            if ((!animator || !animator.isActiveAndEnabled) ||
                !upper || !lower || !hand || LeftArmOccupied())
            {
                StopGesture();
                return;
            }

            elapsed += Time.deltaTime;
            float releaseAt = extendSeconds + holdSeconds;
            float weight = elapsed <= extendSeconds
                ? Mathf.SmoothStep(0f, 1f, elapsed / extendSeconds)
                : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - releaseAt) / recoverSeconds);
            if (weight <= 0f)
            {
                if (elapsed >= releaseAt + recoverSeconds) StopGesture();
                return;
            }

            Vector3 aim = target - upper.position;
            Vector3 upperVector = lower.position - upper.position;
            Vector3 lowerVector = hand.position - lower.position;
            if (aim.sqrMagnitude < .0001f || upperVector.sqrMagnitude < .0001f ||
                lowerVector.sqrMagnitude < .0001f) return;

            Vector3 direction = aim.normalized;
            Vector3 wrist = upper.position + direction * (upperVector.magnitude + lowerVector.magnitude) * armExtension;
            TwoBoneIk.Solve(upper.position, upperVector.magnitude, lowerVector.magnitude, wrist,
                -transform.right - transform.up, out Vector3 elbow, out Vector3 end);

            upperBase = upper.localRotation;
            lowerBase = lower.localRotation;
            handBase = hand.localRotation;

            RotateToward(upper, upperVector, elbow - upper.position, weight);
            RotateToward(lower, hand.position - lower.position, end - elbow, weight);
            Vector3 palmDirection = index ? index.position - hand.position : hand.position - lower.position;
            RotateToward(hand, palmDirection, target - hand.position, weight);

            upperWritten = upper.localRotation;
            lowerWritten = lower.localRotation;
            handWritten = hand.localRotation;
            applied = true;
        }

        public void Cancel() { RemovePose(); playing = false; }
        private void StopGesture() => playing = false;

        private static void RotateToward(Transform joint, Vector3 from, Vector3 to, float weight)
        {
            if (from.sqrMagnitude < .00001f || to.sqrMagnitude < .00001f) return;
            joint.rotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(from, to), weight) * joint.rotation;
        }

        private void RemovePose()
        {
            if (!applied) return;
            // Do not overwrite an animator or ragdoll that already took ownership of the bone.
            Restore(upper, upperWritten, upperBase);
            Restore(lower, lowerWritten, lowerBase);
            Restore(hand, handWritten, handBase);
            applied = false;
        }

        private static void Restore(Transform bone, Quaternion written, Quaternion baseline)
        {
            if (bone && Mathf.Abs(Quaternion.Dot(bone.localRotation, written)) > .999999f)
                bone.localRotation = baseline;
        }
    }
}
