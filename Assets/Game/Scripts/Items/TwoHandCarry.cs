using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>A body anchor owns the item; each arm follows an authored handle, avoiding an IK parenting cycle.</summary>
    [DefaultExecutionOrder(182)]
    [DisallowMultipleComponent]
    public sealed class TwoHandCarry : MonoBehaviour
    {
        private const float CrouchLoweringInArmLengths = .17f;
        [SerializeField, Min(.05f)] private float liftSeconds = .4f;
        [SerializeField, Min(.05f)] private float settleSeconds = .3f;
        [Tooltip("Height as a fraction of measured shoulder height above the character origin.")]
        [SerializeField, Range(.35f, .95f)] private float carryHeight = .88f;
        [SerializeField, Min(.05f)] private float bodyClearance = .1f;
        [Tooltip("Wrist distance from the shoulder as a fraction of arm length in the crouched carry.")]
        [SerializeField, Range(.65f, .95f)] private float crouchArmExtension = .86f;
        [Tooltip("Vertical clearance between the top of a crouch-carried item and the Watcher's skull.")]
        [SerializeField, Min(0f)] private float crouchSkullClearance = .045f;
        private ItemHands hands;
        private WatcherUhpaLocomotion watcher;
        private ProceduralRig legacy;
        private WatcherFloatingSkull skull;
        private Renderer[] headSurfaces;
        private CharacterController capsule;
        private Transform anchor;
        private readonly Transform[] bones = new Transform[6];
        private readonly Quaternion[] clean = new Quaternion[6], output = new Quaternion[6], goal = new Quaternion[6];
        private readonly Quaternion[] basis = new Quaternion[2], cradleBasis = new Quaternion[2];
        private readonly Vector3[] cradlePalm = new Vector3[2];
        private HeldItem item;
        private Vector3 liftFrom;
        private float liftTime, weight;
        private bool applied;

        private void Awake()
        {
            hands = GetComponent<ItemHands>();
            watcher = GetComponent<WatcherUhpaLocomotion>();
            legacy = GetComponent<ProceduralRig>();
            capsule = GetComponent<CharacterController>();
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            skull = animator.GetComponent<WatcherFloatingSkull>();
            if (skull && skull.SkullRenderer) headSurfaces = skull.SkullRenderer.GetComponentsInChildren<Renderer>(true);
            for (int side = 0; side < 2; side++)
            {
                int i = side * 3;
                bones[i] = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, side == 0 ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                bones[i + 1] = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, side == 0 ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                bones[i + 2] = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, side == 0 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                var middle = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, side == 0 ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                var index = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, side == 0 ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
                var little = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, side == 0 ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
                if (bones[i + 2] != null && middle != null && index != null && little != null)
                    basis[side] = Quaternion.LookRotation(
                        bones[i + 2].InverseTransformDirection(middle.position - bones[i + 2].position),
                        bones[i + 2].InverseTransformDirection(Vector3.Cross(index.position - bones[i + 2].position,
                            little.position - bones[i + 2].position)));
                else basis[side] = Quaternion.identity;

                var hand = bones[i + 2];
                if (!hand) continue;
                // Some imported Humanoid avatars leave fingers unassigned even though the mesh uses them.
                var fingers = hand.GetComponentsInChildren<Transform>(true);
                Transform Finger(Transform mapped, string suffix) => mapped ? mapped :
                    System.Array.Find(fingers, bone => bone.name.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase));
                index = Finger(index, "HandIndex1");
                middle = Finger(middle, "HandMiddle1");
                little = Finger(little, "HandPinky1");
                if (index && middle && little)
                {
                    var a = hand.InverseTransformPoint(index.position);
                    var b = hand.InverseTransformPoint(middle.position);
                    var c = hand.InverseTransformPoint(little.position);
                    cradlePalm[side] = ItemHands.ResolvePalmContact(a,b,c,.65f,0);
                    var normal = Vector3.Cross(a,c).normalized;
                    cradleBasis[side] = Quaternion.LookRotation(b, normal);
                }
                else cradleBasis[side] = basis[side];
            }
        }

        public bool Attach(HeldItem value)
        {
            if (value == null || !value.HasTwoHandGrips) return false;
            for (int i = 0; i < bones.Length; i++) if (bones[i] == null) return false;
            if (anchor == null)
            {
                anchor = new GameObject("Two-hand carry anchor").transform;
                anchor.SetParent(transform, false);
            }
            liftFrom = transform.InverseTransformPoint(value.Grip.position);
            anchor.position = value.Grip.position;
            anchor.rotation = transform.rotation;
            item = value; liftTime = 0f;
            value.AttachTo(anchor);
            return true;
        }

        private void Update() { Restore(); }
        private void LateUpdate() { Tick(Time.deltaTime); }
        private void OnDisable() { Restore(); weight = 0f; }
        private void OnDestroy()
        {
            if (anchor != null)
            {
                // Do not let removing the visual controller destroy its held object.
                if (item != null && item.IsHeld) item.Release(Vector3.zero);
                if (Application.isPlaying) Destroy(anchor.gameObject); else DestroyImmediate(anchor.gameObject);
            }
        }

        private void Restore()
        {
            if (!applied) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && Quaternion.Angle(bones[i].localRotation, output[i]) < .01f)
                    bones[i].localRotation = clean[i];
            applied = false;
        }

        public void Tick(float deltaTime)
        {
            if (hands == null || bones[0] == null || bones[3] == null) return;
            Restore();
            float dt = Mathf.Max(0f, deltaTime);
            bool active = item != null && hands.Held == item && item.HandCount == 2;
            weight = Mathf.MoveTowards(weight, active ? 1f : 0f, dt / (active ? liftSeconds : settleSeconds));
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null) clean[i] = bones[i].localRotation;
            if (active)
            {
                liftTime += dt;
                Bounds bounds = item.CarryLocalBounds;
                Vector3 scale = item.transform.lossyScale;
                bool cradle = item.IsBulkyThrowable;
                var rotation = cradle ? item.transform.localRotation : Quaternion.identity;
                var forward = Quaternion.Inverse(rotation) * Vector3.forward;
                var extents = Vector3.Scale(bounds.extents, scale);
                float depth = Mathf.Abs(forward.x*extents.x)+Mathf.Abs(forward.y*extents.y)+Mathf.Abs(forward.z*extents.z);
                Vector3 shoulders = transform.InverseTransformDirection((bones[0].position + bones[3].position) * .5f - transform.position);
                float crouch = watcher && watcher.UhpaOwnsPose ? watcher.CrouchWeight : legacy ? legacy.CrouchWeight : 0f;
                // Keep the back of the item clear of the shoulders as the chest leans over the knees.
                float forwardShift = Mathf.Max(0f, shoulders.z) * crouch;
                Vector3 gripOffset = rotation * Vector3.Scale(item.transform.InverseTransformPoint(item.Grip.position) - bounds.center, scale);
                Vector3 destination = Vector3.up * (shoulders.y * carryHeight)
                    + Vector3.forward * (depth + bodyClearance + forwardShift) + gripOffset;
                if (!cradle && crouch > 0f)
                    destination = CrouchedDestination(destination, bounds, crouch);
                float t = Mathf.Clamp01(liftTime / liftSeconds); t = t * t * (3f - 2f * t);
                anchor.localPosition = Vector3.Lerp(liftFrom, destination, t);
                anchor.localRotation = Quaternion.identity;
                for (int side = 0; side < 2; side++)
                {
                    int i = side * 3;
                    Transform grip = side == 0 ? item.Grip : item.SecondaryGrip;
                    Vector3 outward = transform.right * (side == 0 ? 1f : -1f);
                    var hand = bones[i + 2];
                    var handRotation = cradle
                        ? Quaternion.LookRotation(transform.forward, transform.up) * Quaternion.Inverse(cradleBasis[side])
                        : Quaternion.LookRotation(transform.up, -outward) * Quaternion.Inverse(basis[side]);
                    var target = grip.position;
                    if (cradle) target -= handRotation * Vector3.Scale(cradlePalm[side], hand.lossyScale);
                    Vector3 pole = outward - transform.forward * .15f;
                    if (!cradle) pole = Vector3.Lerp(pole, outward * .45f - transform.up, crouch);
                    Solve(bones[i], bones[i + 1], hand, target, pole);
                    hand.rotation = handRotation;
                }
                for (int i = 0; i < bones.Length; i++) if (bones[i] != null) goal[i] = bones[i].localRotation;
            }
            if (weight <= 0f) { item = null; return; }
            float blend = weight * weight * (3f - 2f * weight);
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null)
                {
                    output[i] = Quaternion.Slerp(clean[i], goal[i], blend);
                    bones[i].localRotation = output[i];
                }
            applied = true;
        }

        private Vector3 CrouchedDestination(Vector3 destination, Bounds bounds, float weight)
        {
            // Measure reach and clearance in metres so the pose also works on a scaled player.
            Vector3 local = transform.InverseTransformDirection(transform.TransformVector(destination));
            Vector3 primary = transform.InverseTransformDirection(item.Grip.position - anchor.position);
            Vector3 secondary = transform.InverseTransformDirection(item.SecondaryGrip.position - anchor.position);
            float reach = Mathf.Min(ArmLength(0), ArmLength(3));

            // Lower the item away from the face. Use the higher extent of its actual rotated bounds
            // and allow for skull lag by checking both the last rendered pose and its new target.
            float itemHalfHeight = ProjectedHalfHeight(item.transform, item.transform.rotation, bounds.extents, transform.up);
            float itemCenter = Vector3.Dot(item.transform.TransformPoint(bounds.center) - anchor.position, transform.up);
            float preferredY = local.y - CrouchLoweringInArmLengths * reach * weight;
            if (headSurfaces != null && skull && skull.SkullRenderer && skull.TryGetLivingPose(out var skullTarget, out var skullRotation))
            {
                Transform headRoot = skull.SkullRenderer.transform;
                Quaternion turn = skullRotation * Quaternion.Inverse(headRoot.rotation);
                Vector3 up = transform.up;
                var absoluteUp = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
                foreach (Renderer surface in headSurfaces)
                {
                    if (!surface) continue;
                    Bounds rendered = surface.bounds;
                    float renderedBottom = Vector3.Dot(rendered.center - transform.position, up) - Vector3.Dot(rendered.extents, absoluteUp);
                    Vector3 center = skullTarget + turn * (surface.transform.TransformPoint(surface.localBounds.center) - headRoot.position);
                    float targetBottom = Vector3.Dot(center - transform.position, up)
                        - ProjectedHalfHeight(surface.transform, turn * surface.transform.rotation, surface.localBounds.extents, up);
                    float clearHeight = Mathf.Min(targetBottom, renderedBottom) - crouchSkullClearance - itemCenter - itemHalfHeight;
                    preferredY = Mathf.Min(preferredY, clearHeight);
                }
            }
            if (capsule != null)
            {
                float floor = Vector3.Dot(transform.TransformVector(capsule.center - Vector3.up * (.5f * capsule.height)), transform.up);
                preferredY = Mathf.Max(preferredY, floor + crouchSkullClearance - itemCenter + itemHalfHeight);
            }
            local.y = preferredY;

            float right = ReachForwardLimit(0, primary, local);
            float left = ReachForwardLimit(3, secondary, local);
            local.z = Mathf.Lerp(local.z, Mathf.Min(right, left), weight);
            return transform.InverseTransformVector(transform.TransformDirection(local));
        }

        private float ArmLength(int arm) => Vector3.Distance(bones[arm].position, bones[arm + 1].position)
            + Vector3.Distance(bones[arm + 1].position, bones[arm + 2].position);

        private float ReachForwardLimit(int arm, Vector3 gripOffset, Vector3 target)
        {
            Vector3 shoulder = transform.InverseTransformDirection(bones[arm].position - transform.position);
            Vector3 wrist = target + gripOffset - shoulder;
            float reach = ArmLength(arm) * crouchArmExtension;
            return shoulder.z - gripOffset.z + Mathf.Sqrt(Mathf.Max(0f, reach * reach - wrist.x * wrist.x - wrist.y * wrist.y));
        }

        private static float ProjectedHalfHeight(Transform shape, Quaternion rotation, Vector3 extents, Vector3 up)
        {
            Vector3 localUp = Quaternion.Inverse(rotation) * up;
            Vector3 size = Vector3.Scale(extents, shape.lossyScale);
            return Mathf.Abs(size.x * localUp.x) + Mathf.Abs(size.y * localUp.y) + Mathf.Abs(size.z * localUp.z);
        }

        private static void Solve(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
        {
            Vector3 origin = upper.position;
            float a = Vector3.Distance(origin, lower.position), b = Vector3.Distance(lower.position, hand.position);
            Vector3 delta = target - origin;
            if (a < .001f || b < .001f || delta.sqrMagnitude < .000001f) return;
            float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .002f, a + b - .002f);
            Vector3 direction = delta.normalized, bend = Vector3.ProjectOnPlane(pole, direction).normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            Vector3 elbow = origin + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - origin, elbow - origin) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, origin + direction * d - lower.position) * lower.rotation;
        }
    }
}