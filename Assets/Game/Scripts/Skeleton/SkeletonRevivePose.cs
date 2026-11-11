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
        [SerializeField, Range(0f, .25f)] private float inwardReach = .08f;
        private SkeletonBody body;
        private SkeletonPartView held;
        private Transform upper, forearm, hand;
        private Quaternion upperBase, forearmBase, handBase, heldWrist;
        private Transform restArm;
        private Quaternion restUpper, restForearm, restHand;
        private GripPoseProfile skullGrip;
        private float weight, gestureTime;
        private bool finishing;
        public bool Channeling { get; private set; }
        public float Progress { get; private set; }
        public float PoseWeight => weight;

        private void Awake()
        {
            body = GetComponent<SkeletonBody>();
            skullGrip = Resources.Load<GripPoseProfile>("Skeleton/PlayerSkullGrip");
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
                Progress = weight = gestureTime = 0f;
                finishing = false;
                if (!body.Grip) return;
                heldWrist = Quaternion.Inverse(body.transform.rotation) * body.Grip.parent.rotation;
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
            Quaternion socketInHand = Quaternion.Inverse(h.rotation) * body.Grip.rotation;
            Quaternion wristRotation = !left && skullGrip
                ? space.rotation * Quaternion.Euler(skullGrip.WristEuler) * Quaternion.Inverse(socketInHand)
                : space.rotation * heldWrist;

            Vector3 heldOrigin = !left && skullGrip ? body.Grip.TransformPoint(skullGrip.ItemPosition) : body.Grip.position;
            Vector3 skullOffset = wristRotation * (Quaternion.Inverse(h.rotation) * (heldOrigin - h.position));

            // Solve from the mesh's rest axes, as with other held objects. The walking pose
            // can already contain axial rotation that moving the elbow alone cannot correct.
            u.localRotation = restUpper;
            f.localRotation = restForearm;
            h.localRotation = restHand;
            float length = Vector3.Distance(u.position, f.position) + Vector3.Distance(f.position, h.position);
            // Gather the skull in slightly, then present it forward as the threads take over.
            float gather = Ease(.27f, .50f, gestureTime) * (1f - Ease(.52f, .73f, gestureTime));
            float offer = Ease(.59f, .77f, gestureTime);
            var ownSkull = body.Socket(SkeletonSlot.Skull);
            float up = ownSkull ? Vector3.Dot(ownSkull.position - u.position - skullOffset, space.up) : 0f;
            up = Mathf.Clamp(up, -.65f * length, .65f * length);
            float inward = inwardReach * length;
            up += .035f * gather - .025f * offer;
            float radius = (extension - .13f * gather) * length;
            float forward = Mathf.Sqrt(Mathf.Max(0f, radius * radius - up * up - inward * inward));
            var target = u.position + space.TransformDirection(new Vector3(-side * inward, up, forward));
            var pole = space.TransformDirection(new Vector3((.42f + .23f * gather) * side, -1f, 0f));
            ItemCarryPose.SolveArm(u, f, h, target, pole);
            ItemCarryPose.ShareWristTwist(f, h, wristRotation, .5f);
            u.localRotation = Quaternion.Slerp(upperBase, u.localRotation, phase);
            f.localRotation = Quaternion.Slerp(forearmBase, f.localRotation, phase);
            h.localRotation = Quaternion.Slerp(handBase, h.localRotation, phase);
        }

        private static float Ease(float start, float end, float time) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private void RestoreBasePose()
        {
            if (upper) upper.localRotation = upperBase;
            if (forearm) forearm.localRotation = forearmBase;
            if (hand) hand.localRotation = handBase;
            upper = forearm = hand = null;
        }
    }
}
