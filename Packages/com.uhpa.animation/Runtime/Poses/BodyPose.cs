using System.Collections.Generic;
using System.Collections.ObjectModel;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Poses
{
    public sealed class BodyPose
    {
        public Pose Root
        {
            get;
        }
        public IReadOnlyDictionary<BoneRole, Pose> WorldBones
        {
            get;
        }
        public IReadOnlyDictionary<BoneRole, Pose> LocalBones
        {
            get;
        }
        public BodyPose(RigBinding binding)
        {
            Root = new Pose(binding.Root.position, binding.Root.rotation);
            var world = new Dictionary<BoneRole, Pose>();
            var local = new Dictionary<BoneRole, Pose>();
            foreach (var pair in binding.Bones)
            {
                world[pair.Key] = new Pose(pair.Value.position, pair.Value.rotation);
                local[pair.Key] = new Pose(pair.Value.localPosition, pair.Value.localRotation);
            }
            WorldBones = new ReadOnlyDictionary<BoneRole, Pose>(world);
            LocalBones = new ReadOnlyDictionary<BoneRole, Pose>(local);
        }
    }
}
