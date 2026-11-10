using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Shrinks the owner's OWN skull to a point every frame, the first-person classic: with the
    /// eye riding a forward boom off the head bone, any hard pitch down (or a wall shoving the
    /// boom in) puts the player's own cranium between the lens and the world — a screen-filling
    /// tour of their orbits from the inside. Scale-to-zero removes exactly the head and its
    /// children from every mesh pass while the bone's position and rotation stay intact, so
    /// HeadYawLook, the head spring and the camera keep reading the same skull they always did.
    ///
    /// Other players are never affected: in multiplayer they render their own replica of this
    /// body, and this component only runs on the possessed instance. The known cost is honest
    /// and accepted — the owner's shadow is headless too (same geometry feeds the shadow pass),
    /// which nobody has ever noticed in thirty years of the trick.
    ///
    /// Order 200: after ProceduralRig (100), HeadYawLook (120), PlayerHeadCamera (150) and the
    /// ragdoll's bone copy, so nothing downstream un-shrinks or re-reads the scale. Stays active
    /// through death on purpose: the dead camera is glued right next to the physics skull, the
    /// one place the visual skull would fill the lens again.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class HeadSelfHide : MonoBehaviour
    {
        [SerializeField] private Animator rigAnimator;

        private Transform head;
        private Vector3 restScale;

        public Transform HeadBone => head;
        public Vector3 VisibleHeadScale => restScale;

        private void Awake()
        {
            if (rigAnimator == null)
            {
                rigAnimator = GetComponentInChildren<Animator>();
            }

            if (rigAnimator != null)
            {
                head = rigAnimator.GetBoneTransform(HumanBodyBones.Head);
            }

            if (head != null)
            {
                restScale = head.localScale;
            }
        }

        private void LateUpdate()
        {
            if (head != null)
            {
                head.localScale = restScale * 0.0001f;
            }
        }

        private void OnDisable()
        {
            if (head != null)
            {
                head.localScale = restScale;
            }
        }
    }
}
