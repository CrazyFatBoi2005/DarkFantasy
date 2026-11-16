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
        [SerializeField, Tooltip("One-handed crawl target in arm lengths, beside the head to clear the face and floor.")]
        private Vector3 crawlWristOffset = new Vector3(.8f, .25f, .45f);
        [SerializeField, Range(0f, 75f), Tooltip("Clavicle protraction while carrying; preserves bone lengths.")]
        private float shoulderForwardDegrees = 25f;
        [SerializeField, Min(.02f)] private float blendSeconds = .22f;
        [SerializeField, Min(.01f)] private float positionResponse = .1f;
        [SerializeField, Range(0f, 75f)] private float gazePitchInfluence = 10f;
        [SerializeField, Tooltip("Elbow bend direction in body axes.")]
        private Vector3 elbowPole = new Vector3(1f, -.55f, -.2f);
        [SerializeField, Range(0f, 1f), Tooltip("Share axial hand rotation with the forearm instead of twisting only the wrist skin.")]
        private float forearmTwistShare = .5f;

        [Header("First-person display target")]
        [SerializeField, Tooltip("Common viewport X/Y and camera-space depth in metres. Profiles add a small trim.")]
        private Vector3 displayViewport = new Vector3(.79f, .5f, .30f);
        public Vector3 BaseDisplayViewport => displayViewport;
        [Header("Soft wrist sway")]
        [SerializeField, Tooltip("Maximum walk pitch/yaw/roll in degrees, scaled by each item's Carry Sway.")]
        private Vector3 walkSwayDegrees = new Vector3(1.2f, .6f, 1f);
        [SerializeField, Min(.01f)] private float swayResponse = .16f;
        [SerializeField, Range(0f, 3f)] private float turnSwayDegrees = 1.5f;
        private Vector3 swayAngles;
        private Quaternion previousView;
        private HeldItem swayItem;
        private Locomotion.PlayerBodyMover swayMover;
        private Locomotion.WatcherUhpaLocomotion swayGait;
        public static Vector3 ResolveSwayAngles(float phase, float speed, Vector2 turnRate, Vector3 walkDegrees, float turnDegrees)
        {
            float t = phase * Mathf.PI * 2f;
            var walk = Vector3.Scale(walkDegrees, new Vector3(Mathf.Sin(t * 2f), Mathf.Sin(t), Mathf.Cos(t))) * Mathf.Clamp01(speed);
            return walk + new Vector3(Mathf.Clamp(-turnRate.x / 120f, -1f, 1f), Mathf.Clamp(-turnRate.y / 120f, -1f, 1f), 0f) * turnDegrees;
        }
        public Vector3 DisplayViewport(GripPoseProfile profile)
        {
            var p = displayViewport + (profile ? profile.DisplayTrim : Vector3.zero);
            return new Vector3(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y), Mathf.Max(.1f, p.z));
        }
        public static Vector3 SolveDisplayWrist(Vector3 displayWorld, Quaternion socketRotation,
            Vector3 displayInSocket, Quaternion wristRotation, Vector3 socketOffsetInWrist)
            => displayWorld - socketRotation * displayInSocket - wristRotation * socketOffsetInWrist;

        private ItemHands hands;
        private ItemThrowMotion throwing;
        private Locomotion.ProceduralRig posture;
        private Transform upper, lower, hand, shoulder;
        private Quaternion cleanShoulder, outputShoulder;
        private readonly Quaternion[] clean = new Quaternion[3], output = new Quaternion[3];
        private bool applied, seeded, displayWasActive;
        private float weight;
        private Vector3 smoothedTarget;
        private Quaternion restUpper, restLower, restHand;

        private void Awake()
        {
            hands = GetComponent<ItemHands>();
            throwing = GetComponent<ItemThrowMotion>();
            posture = GetComponent<Locomotion.ProceduralRig>();
            swayMover = GetComponent<Locomotion.PlayerBodyMover>();
            swayGait = GetComponent<Locomotion.WatcherUhpaLocomotion>();
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            shoulder = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightShoulder);
            upper = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperArm);
            lower = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightLowerArm);
            hand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightHand);
            restUpper = BindRotation(animator, upper);
            restLower = BindRotation(animator, lower);
            restHand = BindRotation(animator, hand);
        }

        internal static Quaternion BindRotation(Animator animator, Transform bone)
        {
            if (bone == null) return Quaternion.identity;
            foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.sharedMesh == null) continue;
                var bones = skin.bones;
                int child = System.Array.IndexOf(bones, bone), parent = System.Array.IndexOf(bones, bone.parent);
                var poses = skin.sharedMesh.bindposes;
                if (child >= 0 && parent >= 0 && child < poses.Length && parent < poses.Length)
                    return (poses[parent] * poses[child].inverse).rotation;
            }
            return bone.localRotation;
        }
        // Whoever owns the pose says how far down the body is: UHPA's crawl blend, else the legacy rig's.
        private float CrawlWeight => swayGait && swayGait.UhpaOwnsPose ? swayGait.CrawlWeight : posture != null ? posture.CrawlWeight : 0f;
        private void Update() { Restore(); }
        private void LateUpdate() { Tick(Time.deltaTime); }
        private void OnDisable() { Restore(); weight = 0f; seeded = false; swayItem = null; swayAngles = Vector3.zero; }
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
            bool active = (hands.isActiveAndEnabled || hands.IsRemotePresentation) && item != null && item.IsHeld && item.HandCount == 1;
            if (throwing != null && throwing.ControlsArmPose) { weight = 0f; seeded = false; swayItem = null; return; }
            weight = Mathf.MoveTowards(weight, active ? 1f : 0f, Mathf.Max(0f, deltaTime) / blendSeconds);
            if (weight <= 0f) { seeded = false; swayItem = null; return; }
            // Once released, let locomotion take over; never alter the released object's transform.
            if (!active) { seeded = false; swayItem = null; return; }
            Transform socket = hands.RightSocket;
            if (socket == null) return;
            clean[0] = upper.localRotation; clean[1] = lower.localRotation; clean[2] = hand.localRotation;
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            Camera camera = hands.IsRemotePresentation ? null : hands.OwnerViewCamera;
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
            Vector3 offset = Vector3.Lerp(item.ResolveCarryWristOffset(wristOffset), crawlWristOffset, CrawlWeight);
            Vector3 target = upper.position + (right * offset.x + transform.up * offset.y + forward * offset.z) * length;
            if (item.StabilizeCarryEyeHeight && camera != null && CrawlWeight < .01f)
                target.y = camera.transform.position.y + item.CarryEyeHeightOffset + forward.y * length;
            Quaternion gripInItem = Quaternion.Inverse(item.transform.rotation) * item.Grip.rotation;
            Quaternion socketInHand = Quaternion.Inverse(hand.rotation) * socket.rotation;
            Quaternion itemRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, transform.up), transform.up) * item.CarryRotation;
            Quaternion wristRotation = itemRotation * gripInItem * Quaternion.Inverse(socketInHand);
            if (item.GripProfile)
                wristRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, transform.up), transform.up)
                    * Quaternion.Euler(item.GripProfile.WristEuler) * Quaternion.Inverse(socketInHand);
            var profile = item.GripProfile;
            bool displayActive = camera && profile && profile.DisplayAnchorEnabled && CrawlWeight < .01f;
            Quaternion sway = Quaternion.identity;
            if (camera)
            {
                if (swayItem != item) { swayItem = item; previousView = camera.transform.rotation; swayAngles = Vector3.zero; }
                var delta = Quaternion.Inverse(previousView) * camera.transform.rotation;
                previousView = camera.transform.rotation;
                var rate = deltaTime > .0001f ? new Vector2(Mathf.DeltaAngle(0, delta.eulerAngles.x), Mathf.DeltaAngle(0, delta.eulerAngles.y)) / deltaTime : Vector2.zero;
                float speed = swayMover ? Vector3.ProjectOnPlane(swayMover.WorldVelocity, Vector3.up).magnitude / Mathf.Max(.1f, swayMover.WalkSpeed) : 0f;
                float phase = swayGait && swayGait.UhpaOwnsPose ? swayGait.CarryGaitPhase : 0f;
                var desired = ResolveSwayAngles(phase, speed, rate, walkSwayDegrees, turnSwayDegrees) * item.CarrySway;
                if (CrawlWeight > .01f) desired = Vector3.zero;
                swayAngles = Vector3.Lerp(swayAngles, desired, 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) / Mathf.Max(.01f, swayResponse)));
                sway = Quaternion.Euler(swayAngles);
            }
            if (displayActive)
            {
                // Rotate around the authored display point, then solve the real wrist backwards.
                // Both item and fingers follow the same hand; neither saved contact is edited.
                Quaternion socketRotation = camera.transform.rotation * sway * profile.DisplaySocketRotation;
                wristRotation = socketRotation * Quaternion.Inverse(socketInHand);
                // Inverse of the existing item -> socket attachment. The item remains parented
                // to the real hand; IK moves the hand to satisfy the display anchor.
                Vector3 displayInSocket = profile.ItemPosition + profile.ItemRotation * Vector3.Scale(profile.DisplayPoint, item.transform.localScale);
                Vector3 wristToSocket = Quaternion.Inverse(hand.rotation) * (socket.position - hand.position);
                target = SolveDisplayWrist(camera.ViewportToWorldPoint(DisplayViewport(profile)), socketRotation,
                    Vector3.Scale(socket.lossyScale, displayInSocket), wristRotation, wristToSocket);
            }
            // Smooth edits in camera space so camera turns do not drag the display anchor.
            Transform targetFrame = displayActive ? camera.transform : transform;
            if (displayActive != displayWasActive) seeded = false;
            displayWasActive = displayActive;
            Vector3 local = targetFrame.InverseTransformPoint(target);
            if (!seeded) { smoothedTarget = local; seeded = true; }
            smoothedTarget = Vector3.Lerp(smoothedTarget, local, 1f - Mathf.Exp(-Mathf.Max(0f, deltaTime) / positionResponse));
            // A positional IK solve cannot remove the gait's axial twist. Seed from the
            // mesh bind frame so walking cannot flatten the elbow while the wrist stays fixed.
            upper.localRotation = restUpper;
            lower.localRotation = restLower;
            hand.localRotation = restHand;
            SolveArm(upper, lower, hand, targetFrame.TransformPoint(smoothedTarget), transform.TransformDirection(item.GripProfile ? item.GripProfile.ElbowPole : elbowPole));
            ShareWristTwist(lower, hand, wristRotation, forearmTwistShare);
            hand.rotation = wristRotation;
            float blend = weight * weight * (3f - 2f * weight);
            upper.localRotation = Quaternion.Slerp(clean[0], upper.localRotation, blend);
            lower.localRotation = Quaternion.Slerp(clean[1], lower.localRotation, blend);
            hand.localRotation = Quaternion.Slerp(clean[2], hand.localRotation, blend);
            output[0] = upper.localRotation; output[1] = lower.localRotation; output[2] = hand.localRotation;
            applied = true;
        }

        public static void ShareWristTwist(Transform lower, Transform hand, Quaternion desired, float share)
        {
            Vector3 axis = (hand.position - lower.position).normalized;
            if (axis.sqrMagnitude < .5f) return;
            Quaternion delta = desired * Quaternion.Inverse(hand.rotation);
            float angle = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), axis), delta.w) * Mathf.Rad2Deg;
            angle = Mathf.DeltaAngle(0f, angle);
            lower.rotation = Quaternion.AngleAxis(angle * Mathf.Clamp01(share), axis) * lower.rotation;
            hand.rotation = desired;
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
