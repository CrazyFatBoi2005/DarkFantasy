using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Resolves authored anatomy for generic characters without invoking Humanoid-only APIs.</summary>
    public static class CharacterBones
    {
        public static Transform Resolve(Animator animator, HumanBodyBones bone)
        {
            if (animator == null || bone < 0 || bone >= HumanBodyBones.LastBone) return null;
            if (animator.isHuman) return animator.GetBoneTransform(bone);
            var locomotion = animator.GetComponentInParent<WatcherUhpaLocomotion>(true);
            return locomotion != null ? locomotion.ResolveBone(animator, bone) : null;
        }
    }
}