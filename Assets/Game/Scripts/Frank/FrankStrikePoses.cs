using System;
using UnityEngine;

namespace DarkFantasy.Frank
{
    /// <summary>Frank's paired attack poses, sampled on the same frame as the gameplay and Watcher reaction.</summary>
    public sealed class FrankStrikePoses : ScriptableObject
    {
        [SerializeField] private HumanBodyBones[] bones;
        [SerializeField] private Vector3[] hips;
        [SerializeField] private Quaternion[] rotations;

        public int FrameCount => hips.Length;

        public Transform[] Bind(Animator animator) => Array.ConvertAll(bones, animator.GetBoneTransform);

        public void Apply(Transform[] joints, int frame)
        {
            // Hips is the first binding. The Animator supplies all bones outside the authored attack.
            joints[0].localPosition = hips[frame];
            int first = frame * joints.Length;
            for (int i = 0; i < joints.Length; i++)
                joints[i].localRotation = rotations[first + i];
        }

#if UNITY_EDITOR
        public void SetFrames(HumanBodyBones[] trackBones, Vector3[] hipPositions, Quaternion[] localRotations)
        {
            bones = trackBones;
            hips = hipPositions;
            rotations = localRotations;
        }
#endif
    }
}
