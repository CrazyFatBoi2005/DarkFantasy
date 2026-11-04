using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Stabilizes the actual carrying arm; all cameras see the same bones and item.</summary>
    [DefaultExecutionOrder(178), DisallowMultipleComponent, RequireComponent(typeof(ItemHands))]
    public sealed class ItemCarryPose : MonoBehaviour
    {
        [Header("Physical carry pose")]
        [SerializeField, Tooltip("Wrist target from shoulder in arm lengths: right, up, forward.")]
        private Vector3 wristOffset = new Vector3(.08f, .08f, .93f);
        [SerializeField, Range(0f, 75f), Tooltip("Clavicle protraction while carrying; preserves bone lengths.")]
        private float shoulderForwardDegrees = 60f;
        [SerializeField, Min(.02f)] private float blendSeconds = .22f;
        [SerializeField, Min(.01f)] private float positionResponse = .1f;
        [SerializeField, Range(0f, 30f)] private float gazePitchInfluence = 10f;
        [SerializeField, Tooltip("Elbow bend direction in body axes.")]
        private Vector3 elbowPole = new Vector3(1f, -.55f, -.2f);

        private ItemHands hands;
        private ItemThrowMotion throwing;
        private Transform upper, lower, hand, shoulder;
        private Quaternion cleanShoulder, outputShoulder;
        private readonly Quaternion[] clean = new Quaternion[3], output = new Quaternion[3];
        private bool applied, seeded;
        private float weight;
        private Vector3 smoothedTarget;

        private void Awake()
        {
            hands = GetComponent<ItemHands>();
            throwing = GetComponent<ItemThrowMotion>();
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            shoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
        private void Update() { Restore(); }
        private void LateUpdate() { Tick(Time.deltaTime); }
        private void OnDisable() { Restore(); weight = 0f; seeded = false; }
        private void Restore()
        {
            if (!applied) return;
            if (shoulder != null && Quaternion.Angle(shoulder.localRotation, outputShoulder) < .01f) shoulder.localRotation = cleanShoulder;
            RestoreBone(upper, 0); RestoreBone(lower, 1); RestoreBone(hand, 2);
            applied = false;
        }

        private void RestoreBone(Transform bone, int index)
        {
            if (bone != null && Quaternion.Angle(bone.localRotation, output[index]) < .01f) bone.localRotation = clean[index];
        }

        public void Tick(float deltaTime)
        {
            Restore();
            if (hands == null || upper == null || lower == null || hand == null) return;
            if (throwing == null) throwing = GetComponent<ItemThrowMotion>();
            HeldItem item = hands.Held;
            bool active = hands.isActiveAndEnabled && item != null && item.IsHeld && item.HandCount == 1;
            if (throwing != null && throwing.ControlsArmPose) { weight = 0f; seeded = false; return; }
            weight = Mathf.MoveTowards(weight, active ? 1f : 0f, Mathf.Max(0f, deltaTime) / blendSeconds);
            if (weight <= 0f) { seeded = false; return; }
            // Once released, let locomotion take over; never alter the released object's transform.
            if (!active) { seeded = false; return; }
            Transform socket = hands.RightSocket;
            if (socket == null) return;
            clean[0] = upper.localRotation; clean[1] = lower.localRotation; clean[2] = hand.localRotation;
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            Camera camera = hands.OwnerViewCamera;
            Vector3 forward = camera != null ? Vector3.ProjectOnPlane(camera.transform.forward, transform.up).normalized : transform.forward;
            if (forward.sqrMagnitude < .5f) forward = transform.forward;
            Vector3 right = Vector3.Cross(transform.up, forward).normalized;
            if (shoulder != null)
            {
                cleanShoulder = shoulder.localRotation;
                Vector3 from = upper.position - shoulder.position;
                float radians = shoulderForwardDegrees * Mathf.Deg2Rad;
                Vector3 toward = right * Mathf.Cos(radians) + forward * Mathf.Sin(radians);
                toward = toward * Vector3.ProjectOnPlane(from, transform.up).magnitude + transform.up * Vector3.Dot(from, transform.up);
                Quaternion original = shoulder.localRotation;
                shoulder.rotation = Quaternion.FromToRotation(from, toward) * shoulder.rotation;
                shoulder.localRotation = Quaternion.Slerp(original, shoulder.localRotation, weight * weight * (3f - 2f * weight));
                outputShoulder = shoulder.localRotation;
            }
            float pitch = camera != null ? Mathf.Clamp(Mathf.Asin(Mathf.Clamp(camera.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg,
                -gazePitchInfluence, gazePitchInfluence) : 0f;
            forward = Quaternion.AngleAxis(-pitch, right) * forward;
            Vector3 target = upper.position + (right * wristOffset.x + transform.up * wristOffset.y + forward * wristOffset.z) * length;
            Vector3 local = transform.InverseTransformPoint(target);
            if (!seeded) { smoothedTarget = local; seeded = true; }
            smoothedTarget = Vector3.Lerp(smoothedTarget, local, 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) / positionResponse));
            Quaternion gripInItem = Quaternion.Inverse(item.transform.rotation) * item.Grip.rotation;
            Quaternion socketInHand = Quaternion.Inverse(hand.rotation) * socket.rotation;
            Quaternion itemRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, transform.up), transform.up) * item.CarryRotation;
            Quaternion wristRotation = itemRotation * gripInItem * Quaternion.Inverse(socketInHand);
            SolveArm(upper, lower, hand, transform.TransformPoint(smoothedTarget), transform.TransformDirection(elbowPole));
            hand.rotation = wristRotation;
            float blend = weight * weight * (3f - 2f * weight);
            upper.localRotation = Quaternion.Slerp(clean[0], upper.localRotation, blend);
            lower.localRotation = Quaternion.Slerp(clean[1], lower.localRotation, blend);
            hand.localRotation = Quaternion.Slerp(clean[2], hand.localRotation, blend);
            output[0] = upper.localRotation; output[1] = lower.localRotation; output[2] = hand.localRotation;
            applied = true;
        }

        public static void SolveArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
        {
            Vector3 origin = upper.position;
            float a = Vector3.Distance(origin, lower.position), b = Vector3.Distance(lower.position, hand.position);
            Vector3 delta = target - origin;
            if (a < .001f || b < .001f || delta.sqrMagnitude < .000001f) return;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .0001f, a + b - .0001f);
            Vector3 direction = delta.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            if (bend.sqrMagnitude < .5f) bend = Vector3.ProjectOnPlane(Vector3.up, direction).normalized;
            if (bend.sqrMagnitude < .5f) bend = Vector3.ProjectOnPlane(Vector3.right, direction).normalized;
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            Vector3 elbow = origin + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - origin, elbow - origin) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, origin + direction * distance - lower.position) * lower.rotation;
        }
    }
}
