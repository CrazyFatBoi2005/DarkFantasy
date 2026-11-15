using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Camera-directed upper-body aim, throw and recovery over the locomotion pose.</summary>
    [DefaultExecutionOrder(180)]
    [DisallowMultipleComponent]
    public sealed class ItemThrowMotion : MonoBehaviour
    {
        [Header("Timing")]
        [SerializeField, Min(.01f)] private float aimSeconds = .25f;
        [SerializeField, Min(.02f)] private float releaseSeconds = .18f;
        [SerializeField, Min(.02f)] private float followThroughSeconds = .22f;
        [SerializeField, Min(.02f)] private float recoverSeconds = .28f;
        [SerializeField, Min(.01f)] private float fingerOpenSeconds = .06f;
        [Header("Arm pose")]
        [Tooltip("Hand offset from the throwing shoulder, in arm-length units: right, up, forward.")]
        [SerializeField] private Vector3 aimOffset = new Vector3(.48f, .62f, -.28f);
        [SerializeField] private Vector3 releaseOffset = new Vector3(.12f, .08f, .88f);
        [SerializeField] private Vector3 ownerAimOffset = new Vector3(.08f, .20f, -.10f);
        [SerializeField] private Vector3 ownerReleaseOffset = new Vector3(-.06f, .08f, .12f);
        [SerializeField] private Vector3 followOffset = new Vector3(-.12f, -.25f, .76f);

        [Header("Shoulder and torso")]
        [SerializeField] private float windupTorsoYaw = 22f;
        [SerializeField] private float releaseTorsoYaw = -12f;
        [SerializeField] private float windupShoulderYaw = 12f;
        [SerializeField] private float releaseShoulderYaw = -7f;
        [SerializeField] private Vector2 torsoPitch = new Vector2(-4f, 7f);

        [Header("Free arm counterweight")]
        [Tooltip("Pitch of the free upper arm during wind-up and release; negative reaches forward.")]
        [SerializeField] private Vector2 counterUpperPitch = new Vector2(-35f, 18f);
        [SerializeField] private Vector2 counterElbowPitch = new Vector2(-22f, -35f);
        [SerializeField] private Vector2 counterShoulderYaw = new Vector2(-6f, 5f);

        private ItemHands hands;
        private Transform upper, lower, hand, torso, shoulder, head;
        private Transform leftShoulder, leftUpper, leftLower;
        private Transform[] poseBones;
        private Quaternion handBasis = Quaternion.identity;
        private readonly Quaternion[] clean = new Quaternion[9];
        private readonly Quaternion[] output = new Quaternion[9];
        private bool applied, throwing, released;
        private HeldItem throwItem;
        private float weight, elapsed, power;
        private bool previewAiming;
        internal void SetPreviewAim(bool value) { previewAiming = value; }
        public bool IsThrowing => throwing;
        public bool ControlsArmPose => throwing || previewAiming || weight > .001f || (hands != null && hands.IsChargingThrow);
        public float OpenFraction { get; private set; }
        public Vector3 OwnerViewOffset
        {
            get
            {
                Vector3 offset = Vector3.Lerp(ownerAimOffset, ownerReleaseOffset,
                    throwing ? Ease(elapsed / releaseSeconds) : 0f) * Ease(weight);
                if (boundLeft) offset.x = -offset.x;
                return offset;
            }
        }

        private bool boundLeft;
        private void Awake() => BindRig();
        private void BindRig()
        {
            hands = GetComponent<ItemHands>();
            boundLeft = hands != null && hands.UsesLeftHand;
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            upper = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            lower = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            hand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            torso = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.UpperChest)
                ?? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Chest) ?? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Spine);
            shoulder = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
            head = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Head);
            leftShoulder = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.RightShoulder : HumanBodyBones.LeftShoulder);
            leftUpper = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            leftLower = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            poseBones = new[] { torso, shoulder, upper, lower, hand, head, leftShoulder, leftUpper, leftLower };
            var middle = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var index = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var little = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, boundLeft ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (hand != null && middle != null && index != null && little != null)
            {
                Vector3 fingers = hand.InverseTransformDirection(middle.position - hand.position).normalized;
                Vector3 normal = hand.InverseTransformDirection(Vector3.Cross(
                    index.position - hand.position, little.position - hand.position)).normalized;
                handBasis = Quaternion.LookRotation(fingers, normal);
            }
        }

        public bool BeginThrow(float powerFraction)
        {
            if (!enabled || hands == null || hands.Held == null || hands.Held.HandCount != 1 || upper == null || lower == null || hand == null || throwing)
                return false;
            throwItem = hands.Held;
            power = Mathf.Clamp01(powerFraction);
            elapsed = 0f; released = false; throwing = true;
            return true;
        }

        public void Cancel()
        {
            throwing = false; released = false; throwItem = null; OpenFraction = 0f;
        }
        private void OnDisable() { Restore(); Cancel(); weight = 0f; }
        private void Update()
        {
            Restore();
            if (hands != null && boundLeft != hands.UsesLeftHand) { Cancel(); weight = 0f; BindRig(); }
        }
        private void LateUpdate() { Tick(Time.deltaTime); }

        private void Restore()
        {
            if (!applied) return;
            for (int i = 0; i < poseBones.Length; i++) RestoreBone(poseBones[i], i);
            applied = false;
        }
        private void RestoreBone(Transform bone, int index)
        {
            if (bone != null && Quaternion.Angle(bone.localRotation, output[index]) < .01f)
                bone.localRotation = clean[index];
        }
        private static float Ease(float value) { value = Mathf.Clamp01(value); return value * value * (3f - 2f * value); }

        public void Tick(float deltaTime)
        {
            if (upper == null || lower == null || hand == null || hands == null) return;
            Restore();
            if (!hands.isActiveAndEnabled || (throwing && !released && hands.Held != throwItem)) Cancel();
            float dt = Mathf.Max(0f, deltaTime);
            bool aiming = hands.isActiveAndEnabled && (hands.IsChargingThrow || previewAiming);
            if (throwing) elapsed += dt;
            float actionEnd = releaseSeconds + followThroughSeconds;
            float targetWeight = aiming || (throwing && elapsed <= actionEnd) ? 1f : 0f;
            weight = Mathf.MoveTowards(weight, targetWeight, dt / (targetWeight > weight ? aimSeconds : recoverSeconds));
            OpenFraction = throwing ? Ease((elapsed - releaseSeconds + fingerOpenSeconds) / fingerOpenSeconds) : 0f;
            for (int i = 0; i < poseBones.Length; i++)
                if (poseBones[i] != null) clean[i] = poseBones[i].localRotation;
            if (weight > 0f)
            {
                Camera view = hands.OwnerViewCamera;
                Vector3 forward = view != null ? view.transform.forward : transform.forward;
                Vector3 right = view != null ? view.transform.right : transform.right;
                Vector3 up = Vector3.Cross(forward, right).normalized;
                float side = boundLeft ? -1f : 1f; right *= side;
                Vector3 offset = aimOffset;
                if (throwing)
                    offset = elapsed <= releaseSeconds
                        ? Vector3.Lerp(aimOffset, releaseOffset, Ease(elapsed / releaseSeconds))
                        : Vector3.Lerp(releaseOffset, followOffset, Ease((elapsed - releaseSeconds) / followThroughSeconds));
                float stroke = throwing ? Ease(elapsed / releaseSeconds) : 0f;
                float poseWeight = Ease(weight);
                Quaternion headWorld = head != null ? head.rotation : Quaternion.identity;
                if (torso != null)
                    torso.rotation = Quaternion.AngleAxis(Mathf.Lerp(windupTorsoYaw, releaseTorsoYaw, stroke) * poseWeight * side, transform.up)
                        * Quaternion.AngleAxis(Mathf.Lerp(torsoPitch.x, torsoPitch.y, stroke) * poseWeight, transform.right) * torso.rotation;
                if (shoulder != null)
                    shoulder.rotation = Quaternion.AngleAxis(Mathf.Lerp(windupShoulderYaw, releaseShoulderYaw, stroke) * poseWeight * side, transform.up) * shoulder.rotation;
                // The shoulder girdle drives the throw; the player's gaze stays independent.
                if (head != null) head.rotation = headWorld;
                float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                Vector3 target = upper.position + (right * offset.x + up * offset.y + forward * offset.z) * length;
                Vector3 pole = right + up * .05f - forward * .5f;
                SolveArm(target, pole);
                Vector3 fingerDirection = (hand.position - lower.position).normalized;
                Vector3 palm = Vector3.ProjectOnPlane(Vector3.Lerp(forward, -up, stroke), fingerDirection).normalized;
                if (palm.sqrMagnitude < .5f) palm = Vector3.ProjectOnPlane(right, fingerDirection).normalized;
                hand.rotation = Quaternion.LookRotation(fingerDirection, palm) * Quaternion.Inverse(handBasis);
                Quaternion a = upper.localRotation, b = lower.localRotation, c = hand.localRotation;
                upper.localRotation = Quaternion.Slerp(clean[2], a, Ease(weight));
                lower.localRotation = Quaternion.Slerp(clean[3], b, Ease(weight));
                hand.localRotation = Quaternion.Slerp(clean[4], c, Ease(weight));
                // The free arm reaches forward in the wind-up, then pulls back with the torso.
                if (leftShoulder != null)
                    leftShoulder.rotation = Quaternion.AngleAxis(
                        Mathf.Lerp(counterShoulderYaw.x, counterShoulderYaw.y, stroke) * poseWeight * side,
                        transform.up) * leftShoulder.rotation;
                if (leftUpper != null)
                    leftUpper.rotation = Quaternion.AngleAxis(
                        Mathf.Lerp(counterUpperPitch.x, counterUpperPitch.y, stroke) * poseWeight,
                        transform.right) * leftUpper.rotation;
                if (leftLower != null)
                    leftLower.rotation = Quaternion.AngleAxis(
                        Mathf.Lerp(counterElbowPitch.x, counterElbowPitch.y, stroke) * poseWeight,
                        transform.right) * leftLower.rotation;
                for (int i = 0; i < poseBones.Length; i++)
                    if (poseBones[i] != null) output[i] = poseBones[i].localRotation;
                applied = true;
            }
            // Release after the arm reaches its release pose, before finger/presentation layers.
            if (throwing && !released && elapsed >= releaseSeconds)
            {
                released = true;
                if (!hands.ReleaseAnimatedThrow(power)) Cancel();
            }
            if (throwing && elapsed >= actionEnd + recoverSeconds) Cancel();
        }

        private void SolveArm(Vector3 target, Vector3 pole)
        {
            Vector3 origin = upper.position;
            float a = Vector3.Distance(origin, lower.position), b = Vector3.Distance(lower.position, hand.position);
            Vector3 delta = target - origin;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            Vector3 direction = delta.normalized;
            if (direction.sqrMagnitude < .5f || a < .001f || b < .001f) return;
            Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            if (bend.sqrMagnitude < .5f) bend = Vector3.ProjectOnPlane(transform.up, direction).normalized;
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 elbow = origin + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - origin, elbow - origin) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, origin + direction * distance - lower.position) * lower.rotation;
        }
    }
}
