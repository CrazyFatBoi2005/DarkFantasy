using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Turns the visible Head bone with the gaze — yaw AND a scaled share of pitch — so the
    /// head is not a camera-only fiction: other players see this zombie LOOK before it turns,
    /// which in a game about reading intent is information, and the owner's own shadow agrees
    /// with what they feel.
    ///
    /// The skull follows the camera COMPLETELY and nothing else: the head spring was removed —
    /// jumps, landings and footfall nods used to nod the skull on their own, and the sixteenth
    /// play test ruled that the head belongs to the player, full stop. Pitch is scaled and
    /// clamped rather than raw: the camera may pitch ±75, and a skull folded 75 degrees against
    /// the spine reads as a broken neck on every silhouette.
    ///
    /// Order 120: after ProceduralRig (100) has posed the skeleton, before PlayerHeadCamera
    /// (150) reads the head's position for the eye. Additive world-rotation on top of the posed
    /// skeleton, same protocol as every writer in this rig: corrective, never absolute.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class HeadYawLook : MonoBehaviour
    {
        [SerializeField] private PlayerBodyMover mover;
        [SerializeField] private Animator rigAnimator;

        [Tooltip("Cap on the VISIBLE head turn, degrees. The gaze itself may lead further; the skull stops here — necks have limits, even dead ones.")]
        [SerializeField] private float maxVisualYaw = 70f;

        [Tooltip("Share of the camera pitch the skull visibly takes. 1 folds the neck as far as the camera looks; 0.7 reads as a creature tilting its head without snapping its spine.")]
        [Range(0f, 1f)]
        [SerializeField] private float pitchScale = 0.7f;

        [Tooltip("Cap on the visible nod, degrees, after Pitch Scale.")]
        [SerializeField] private float maxVisualPitch = 40f;

        private Transform head;
        private DarkFantasy.Skeleton.SkeletonBody skeleton;
        private Quaternion baseLocalRotation;
        private Quaternion lastWritten;
        private bool hasWritten;

        private void Awake()
        {
            skeleton = GetComponentInParent<DarkFantasy.Skeleton.SkeletonBody>();
            if (mover == null)
            {
                mover = GetComponentInParent<PlayerBodyMover>();
            }

            if (rigAnimator == null && mover != null)
            {
                rigAnimator = mover.GetComponentInChildren<Animator>();
            }

            if (rigAnimator != null)
            {
                head = DarkFantasy.Locomotion.CharacterBones.Resolve(rigAnimator, HumanBodyBones.Head);
            }
        }

        public void ApplyRecoveryGaze()
        {
            if (mover != null && mover.RecoveryLookActive) ApplyGaze();
        }

        public bool TryGetNeutralPresentation(out Transform bone, out Quaternion localRotation)
        {
            bone = head;
            localRotation = hasWritten ? baseLocalRotation : head ? head.localRotation : Quaternion.identity;
            return head != null;
        }

        private void LateUpdate()
        {
            if (mover == null || head == null || (!mover.isActiveAndEnabled && !(skeleton && skeleton.Controls)))
            {
                return;
            }

            ApplyGaze();
        }

        private void ApplyGaze()
        {
            if (head == null) return;
            Quaternion incoming = head.localRotation;
            if (!hasWritten || Quaternion.Angle(incoming, lastWritten) >= .05f)
                baseLocalRotation = incoming;
            head.localRotation = baseLocalRotation;
            var routed = skeleton && skeleton.Controls ? skeleton.Controls.ReferenceRotation(skeleton) : Quaternion.identity;
            float lookYaw = skeleton && skeleton.Controls ? Mathf.DeltaAngle(mover.transform.eulerAngles.y, routed.eulerAngles.y) : mover.LookYaw;
            float lookPitch = skeleton && skeleton.Controls ? Mathf.DeltaAngle(0f, routed.eulerAngles.x) : mover.LookPitch;
            float yaw = Mathf.Clamp(lookYaw, -maxVisualYaw, maxVisualYaw);
            float pitch = Mathf.Clamp(
                lookPitch * Mathf.Clamp01(pitchScale), -maxVisualPitch, maxVisualPitch);

            // Yaw about the world vertical, then pitch about the right axis of the TURNED gaze —
            // the same order the camera composes, so the skull and the lens agree at every angle.
            Vector3 gazeRight = Quaternion.AngleAxis(
                mover.transform.eulerAngles.y + lookYaw, Vector3.up) * Vector3.right;
            head.rotation = Quaternion.AngleAxis(pitch, gazeRight)
                            * Quaternion.AngleAxis(yaw, Vector3.up)
                            * head.rotation;
            lastWritten = head.localRotation;
            hasWritten = true;
        }
    }
}
