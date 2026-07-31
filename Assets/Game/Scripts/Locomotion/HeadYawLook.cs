using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Turns the visible Head bone by the mover's gaze lead, so the head scanning ahead of the
    /// body is not a camera-only fiction: other players see this zombie LOOK before it turns,
    /// which in a game about reading intent is information, and the owner's own shadow agrees
    /// with what they feel.
    ///
    /// Pitch stays off the bone on purpose — the camera nods, the skull does not — because the
    /// pitch limit is ±75 and a skull folded 75 degrees against the spine reads as a broken
    /// neck on every silhouette. If a later test wants a hint of visible nod, it gets its own
    /// scaled dial here.
    ///
    /// Order 120: after ProceduralRig (100) has posed the skeleton and the springs have written
    /// the head's sway, before ZombieHeadCamera (150) reads the head's position for the eye.
    /// Additive world-yaw on top of whatever the springs did, same protocol as every writer in
    /// this rig: corrective, never absolute.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class HeadYawLook : MonoBehaviour
    {
        [SerializeField] private PlayerZombieMover mover;
        [SerializeField] private Animator rigAnimator;

        [Tooltip("Cap on the VISIBLE head turn, degrees. The gaze itself may lead further; the skull stops here — necks have limits, even dead ones.")]
        [SerializeField] private float maxVisualYaw = 70f;

        private Transform head;

        private void Awake()
        {
            if (mover == null)
            {
                mover = GetComponentInParent<PlayerZombieMover>();
            }

            if (rigAnimator == null && mover != null)
            {
                rigAnimator = mover.GetComponentInChildren<Animator>();
            }

            if (rigAnimator != null)
            {
                head = rigAnimator.GetBoneTransform(HumanBodyBones.Head);
            }
        }

        private void LateUpdate()
        {
            if (mover == null || head == null || !mover.isActiveAndEnabled)
            {
                return;
            }

            float yaw = Mathf.Clamp(mover.LookYaw, -maxVisualYaw, maxVisualYaw);
            if (Mathf.Abs(yaw) < 0.01f)
            {
                return;
            }

            head.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * head.rotation;
        }
    }
}
