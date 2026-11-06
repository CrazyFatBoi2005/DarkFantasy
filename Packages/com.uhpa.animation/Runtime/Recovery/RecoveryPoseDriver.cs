using System;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UnityEngine;
namespace UHPA.Recovery
{
    public sealed class RecoveryPoseDriver
    {
        private readonly RigBinding rig; private RecoveryPlan current; private float elapsed;
        public RecoveryPoseDriver(RigBinding binding)
        {
            rig = binding ?? throw new ArgumentNullException(nameof(binding));
        }
        public RecoveryProgress Step(RecoveryPlan plan, float dt, in BodyState state)
        {
            if (plan == null)
                return new RecoveryProgress(false, true, 0, "No recovery plan.");
            if (plan.Body.Revision != state.Revision || plan.Body.Available != state.Available)
                return new RecoveryProgress(false, true, 0, "Body changed; plan invalidated.");
            if (plan.Supports.Any(c => !c.Valid))
                return new RecoveryProgress(false, true, 0, "Recovery support disappeared.");
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));
            if (current != plan)
            {
                current = plan;
                elapsed = 0;
            }
            elapsed += dt;
            float fraction = Mathf.Clamp01(elapsed / plan.Duration);
            float weight = fraction * fraction * (3 - 2 * fraction);
            rig.Root.SetPositionAndRotation(Vector3.Lerp(plan.InitialPose.Root.position, plan.TargetPose.Root.position, weight), Quaternion.Slerp(plan.InitialPose.Root.rotation, plan.TargetPose.Root.rotation, weight));
            foreach (var mapping in rig.Definition.Bones.OrderBy(b => b.Path.Count(c => c == '/')))
            {
                var role = mapping.Role;
                var t = rig[role];
                if (t == null || !plan.InitialPose.LocalBones.TryGetValue(role, out var from) || !plan.TargetPose.LocalBones.TryGetValue(role, out var to))
                    continue;
                t.localPosition = Vector3.Lerp(from.position, to.position, weight);
                t.localRotation = Quaternion.Slerp(from.rotation, to.rotation, weight);
            }
            return new RecoveryProgress(fraction >= 1, false, fraction);
        }
        public RecoveryProgress Step(RecoveryPlan plan, float dt) => Step(plan, dt, plan.Body);
    }
}
