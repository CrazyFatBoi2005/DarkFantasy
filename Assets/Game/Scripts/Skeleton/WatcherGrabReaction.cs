using UnityEngine;

namespace DarkFantasy.Skeleton
{
    [DisallowMultipleComponent]
    public sealed class WatcherGrabReaction : MonoBehaviour
    {
        [SerializeField] private AnimationClip reaction;
        [SerializeField] private Transform[] bones = System.Array.Empty<Transform>();

        private Quaternion[] clean;
        private bool sampled;

        public bool IsConfigured => reaction && bones.Length > 0;

        internal void Sample(Animator model, float progress, float weight)
        {
            if (!IsConfigured || weight <= 0f) return;
            clean ??= new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (bones[i]) clean[i] = bones[i].localRotation;
            reaction.SampleAnimation(model.gameObject, Mathf.Clamp01(progress) * reaction.length);
            for (int i = 0; i < bones.Length; i++)
                if (bones[i]) bones[i].localRotation = Quaternion.Slerp(clean[i], bones[i].localRotation, weight);
            sampled = true;
        }

        internal void Restore()
        {
            if (!sampled) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i]) bones[i].localRotation = clean[i];
            sampled = false;
        }

        private void OnDisable() => Restore();
    }
}
