using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    // After both locomotion rigs, before the carried skull copies the hand socket.
    [DefaultExecutionOrder(275), DisallowMultipleComponent]
    public sealed class SkeletonRevivePose : MonoBehaviour
    {
        [SerializeField, Min(.05f)] private float raiseSeconds = .42f;
        [SerializeField, Min(.05f)] private float lowerSeconds = .28f;
        [SerializeField, Min(.05f)] private float finishLowerSeconds = .68f;
        [SerializeField, Range(.8f, .999f)] private float extension = .99f;
        [SerializeField, Range(-30f, 75f), Tooltip("Present the skull beside the gaze so its mesh cannot cover the first-person view.")]
        private float outwardAngle = 10f;
        [SerializeField, Range(15f, 40f), Tooltip("Horizontal bearing beside the gaze; the physical arm reach determines distance.")]
        private float presentationAngle = 28f;
        [SerializeField, Range(-90f, 180f), Tooltip("Turn the upright skull toward the helper while preserving its authored contact with the hand.")]
        private float skullFacingAngle = -45f;
        [SerializeField, Range(0f, 70f)] private float shoulderForwardDegrees = 45f;
        [SerializeField, Range(0f, 60f)] private float shoulderRaiseDegrees = 35f;
        [SerializeField, Range(0f, 60f)] private float lookFollowDegrees = 35f;
        [SerializeField, Min(.01f)] private float lookFollowSeconds = .12f;
        private SkeletonBody body;
        private SkeletonPartView held;
        private Transform upper, forearm, hand, clavicle;
        private Quaternion upperBase, forearmBase, handBase, clavicleBase;
        private Transform restArm;
        private Quaternion restUpper, restForearm, restHand;
        private GripPoseProfile skullGrip;
        private MeshRenderer heldMesh, ownMesh;
        private DarkFantasy.Locomotion.PlayerHeadCamera headView;
        private float weight, gestureTime, followYaw;
        private bool finishing;
        public bool Channeling { get; private set; }
        public float Progress { get; private set; }
        public float PoseWeight => weight;

        private void Awake()
        {
            body = GetComponent<SkeletonBody>();
            skullGrip = Resources.Load<GripPoseProfile>("Skeleton/PlayerSkullGrip");
            headView = GetComponentInChildren<DarkFantasy.Locomotion.PlayerHeadCamera>(true);
        }

        // Reapply the overlay to the new locomotion pose each frame, never to itself.
        private void Update() => RestoreBasePose();
        private void OnDisable()
        {
            RestoreBasePose();
            held = null;
            Channeling = finishing = false;
            weight = Progress = gestureTime = 0f;
        }

        public void TickPresentation(bool pressed, float progress, float dt)
        {
            var part = body && body.World ? body.World.Carried(body.BodyId) : null;
            bool valid = part && part.Slot == SkeletonSlot.Skull && part.OriginalBodyId != body.BodyId &&
                body.World.Body(part.OriginalBodyId) is SkeletonBody other && other && other.AshDead && body.CanInteract;
            bool channeling = pressed && valid;
            if (channeling && held != part)
            {
                held = part;
                heldMesh = part.GetComponentInChildren<MeshRenderer>();
                ownMesh = body.Socket(SkeletonSlot.Skull).GetComponent<MeshRenderer>();
                Progress = weight = gestureTime = followYaw = 0f;
                finishing = false;
                if (!body.Grip) return;
            }

            if (!channeling && Channeling)
            {
                // The held reference is still available after installation, so the pose can
                // finish its follow-through after the server clears the hand slot.
                finishing = held && held.Location == PartLocation.Installed && held.Target == held.OriginalBodyId;
                if (finishing) gestureTime = 1f;
            }
            Channeling = channeling;
            if (channeling) gestureTime = progress;
            Progress = channeling ? progress : 0f;

            float duration = channeling ? raiseSeconds : finishing ? finishLowerSeconds : lowerSeconds;
            weight = Mathf.MoveTowards(weight, channeling ? 1f : 0f, dt / duration);
            if (!channeling && weight <= 0f) held = null;
        }

        private void LateUpdate()
        {
            if (weight <= 0f || !body.CanInteract || !body.Model || !body.Grip) return;
            bool left = body.CarrySlot == SkeletonSlot.LeftArm;
            var u = body.Socket(body.CarrySlot);
            var h = body.Grip.parent;
            var f = h ? h.parent : null;
            if (!u || !f || !h || f == u || !f.IsChildOf(u)) return;

            if (restArm != u)
            {
                restArm = u;
                restUpper = ItemCarryPose.BindRotation(body.Model, u);
                restForearm = ItemCarryPose.BindRotation(body.Model, f);
                restHand = ItemCarryPose.BindRotation(body.Model, h);
            }

            upper = u; forearm = f; hand = h;
            upperBase = u.localRotation; forearmBase = f.localRotation; handBase = h.localRotation;
            var space = body.transform;
            float side = left ? -1f : 1f;
            float phase = Mathf.SmoothStep(0f, 1f, weight);
            clavicle = u.parent;
            clavicleBase = clavicle.localRotation;
            var gaze = body.Controls ? body.Controls.ReferenceRotation(body) : body.SkullLook;
            float desiredYaw = Mathf.Clamp(Mathf.DeltaAngle(space.eulerAngles.y, gaze.eulerAngles.y),
                -lookFollowDegrees, lookFollowDegrees);
            followYaw = Mathf.LerpAngle(followYaw, desiredYaw, 1f - Mathf.Exp(-Time.deltaTime / lookFollowSeconds));
            var aim = Quaternion.AngleAxis(followYaw, space.up) * space.rotation;
            var reach = Quaternion.AngleAxis(-side * shoulderForwardDegrees, space.up) *
                Quaternion.AngleAxis(side * shoulderRaiseDegrees, space.forward) * clavicle.rotation;
            clavicle.rotation = Quaternion.Slerp(clavicle.rotation, reach, phase);
            Quaternion socketInHand = Quaternion.Inverse(h.rotation) * body.Grip.rotation;
            var ownSkull = body.Socket(SkeletonSlot.Skull);
            // The carry profile tilts the skull for a lowered hand. Raising that same
            // wrist points its face below the eye; present it upright for the ritual.
            Quaternion skullRotation = ownSkull
                ? Quaternion.AngleAxis(skullFacingAngle, space.up) * ownSkull.rotation
                : space.rotation * Quaternion.Euler(0f, skullFacingAngle, 0f);
            Quaternion wristRotation = skullRotation *
                Quaternion.Inverse(!left && skullGrip ? skullGrip.ItemRotation : Quaternion.identity) *
                Quaternion.Inverse(socketInHand);

            Vector3 heldOrigin = !left && skullGrip ? body.Grip.TransformPoint(skullGrip.ItemPosition) : body.Grip.position;
            Vector3 skullOffset = wristRotation * (Quaternion.Inverse(h.rotation) * (heldOrigin - h.position));

            // Solve from the mesh's rest axes, as with other held objects. The walking pose
            // can already contain axial rotation that moving the elbow alone cannot correct.
            u.localRotation = restUpper;
            f.localRotation = restForearm;
            h.localRotation = restHand;
            float length = Vector3.Distance(u.position, f.position) + Vector3.Distance(f.position, h.position);
            // Keep the full reach; retracting at eye height makes the skull fill the view.
            float gather = Ease(.27f, .50f, gestureTime) * (1f - Ease(.52f, .73f, gestureTime));
            float offer = Ease(.59f, .77f, gestureTime);
            Vector3 wristToCentre = skullOffset;
            if (heldMesh)
            {
                Vector3 centreInSkull = Quaternion.Inverse(held.transform.rotation) *
                    (heldMesh.bounds.center - held.transform.position);
                wristToCentre += skullRotation * centreInSkull;
            }
            Vector3 eye = ownSkull ? ownSkull.position : u.position;
            if (body.Local && body.PlayerView) eye = body.PlayerView.transform.position;
            else if (headView && headView.TryGetStandingEyePose(out var calibratedEye, out _)) eye = calibratedEye;
            // The floating head can settle above or below the calibrated eye. Keep
            // the held mesh's centre near the eye line within the actual head's height.
            float centreHeight = ownMesh ? Mathf.Clamp(eye.y, ownMesh.bounds.min.y, ownMesh.bounds.max.y) : eye.y;
            float up = centreHeight - u.position.y - wristToCentre.y;
            up = Mathf.Clamp(up, -.65f * length, .65f * length);
            up += .035f * gather - .025f * offer;
            float radius = extension * length;
            float horizontal = Mathf.Sqrt(Mathf.Max(0f, radius * radius - up * up));
            float outward = horizontal * Mathf.Sin(outwardAngle * Mathf.Deg2Rad);
            float forward = horizontal * Mathf.Cos(outwardAngle * Mathf.Deg2Rad);
            var target = u.position + aim * new Vector3(side * outward, up, forward);
            if (heldMesh && ownSkull)
            {
                Vector3 origin = eye - wristToCentre;
                origin += space.up * Vector3.Dot(u.position + space.up * up - origin, space.up);
                var direction = Quaternion.AngleAxis(followYaw + side * presentationAngle, space.up) * space.forward;
                // Intersect the display bearing with the real arm's reach. Rotating only
                // around the shoulder drags the skull across the reticle during free look.
                if (TryResolvePresentationTarget(u.position, radius, origin, direction, out var presented)) target = presented;
            }
            var pole = aim * new Vector3((.42f + .23f * gather) * side, -1f, 0f);
            ItemCarryPose.SolveArm(u, f, h, target, pole);
            ItemCarryPose.ShareWristTwist(f, h, wristRotation, .5f);
            u.localRotation = Quaternion.Slerp(upperBase, u.localRotation, phase);
            f.localRotation = Quaternion.Slerp(forearmBase, f.localRotation, phase);
            h.localRotation = Quaternion.Slerp(handBase, h.localRotation, phase);
        }

        public static bool TryResolvePresentationTarget(Vector3 shoulder, float reach, Vector3 origin,
            Vector3 direction, out Vector3 target)
        {
            target = default;
            if (reach <= 0f || direction.sqrMagnitude < .000001f) return false;
            direction.Normalize();
            Vector3 delta = origin - shoulder;
            float along = Vector3.Dot(delta, direction);
            float discriminant = along * along - (delta.sqrMagnitude - reach * reach);
            if (discriminant < 0f) return false;
            float distance = -along + Mathf.Sqrt(discriminant);
            if (distance <= 0f) return false;
            target = origin + direction * distance;
            return true;
        }

        private static float Ease(float start, float end, float time) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private void RestoreBasePose()
        {
            if (clavicle) clavicle.localRotation = clavicleBase;
            if (upper) upper.localRotation = upperBase;
            if (forearm) forearm.localRotation = forearmBase;
            if (hand) hand.localRotation = handBase;
            upper = forearm = hand = clavicle = null;
        }
    }
}
