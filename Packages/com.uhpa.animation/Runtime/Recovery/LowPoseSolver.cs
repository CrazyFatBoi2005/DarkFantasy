using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Poses;
using UHPA.Solvers;
using UnityEngine;
namespace UHPA.Recovery
{
    public static class LowPoseSolver
    {
        public static BodyPose BuildTarget(RigBinding original, in BodyState state, IReadOnlyList<SupportContact> contacts, Pose ground, out float contactError)
        {
            var clone = CloneSkeleton(original.Root, null);
            clone.gameObject.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                if (!RigBinder.TryBind(clone, original.Definition, out var binding, out var report))
                    throw new InvalidOperationException(string.Join("; ", report.Issues.Select(i => i.Message)));
                contactError = Apply(binding, state, contacts, ground);
                return new BodyPose(binding);
            }
            finally { clone.gameObject.SetActive(false); if (Application.isPlaying) UnityEngine.Object.Destroy(clone.gameObject); else UnityEngine.Object.DestroyImmediate(clone.gameObject); }
        }
        public static float Apply(RigBinding rig, in BodyState state, IReadOnlyList<SupportContact> contacts, Pose ground)
        {
            rig.Root.SetPositionAndRotation(ground.position, ground.rotation);
            foreach (var bone in rig.Definition.Bones.OrderBy(b => b.Path.Count(c => c == '/')))
            {
                var t = rig[bone.Role];
                if (t == null)
                    continue;
                t.localPosition = bone.RestPosition;
                t.localRotation = bone.RestRotation;
            }
            var restWorldRotations = rig.Bones.ToDictionary(p => p.Key, p => p.Value.rotation);
            float height = rig.Height;
            var hips = rig[BoneRole.Hips];
            var spine = rig[BoneRole.Spine];
            var head = rig[BoneRole.Head];
            var uprightHead = head.rotation;
            var torsoDirection = (spine.position - hips.position).normalized;
            hips.position = ground.position + ground.rotation * Vector3.up * (height * .16f);
            hips.rotation = Quaternion.FromToRotation(torsoDirection, ground.rotation * new Vector3(0, .15f, 1).normalized) * hips.rotation;
            head.rotation = uprightHead;
            float error = 0;
            var chains = new[] { new[] { BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand }, new[] { BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand }, new[] { BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot }, new[] { BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot } };
            foreach (var chain in chains)
            {
                var upper = rig[chain[0]];
                var middle = rig[chain[1]];
                var end = rig[chain[2]];
                if (upper == null || middle == null || end == null)
                    continue;
                var contact = contacts.FirstOrDefault(c => c.Role == chain[2]);
                bool available = (state.Available & UHPA.Physics.PhysicsPoseBridge.LimbFor(chain[0])) != 0;
                var endMapping = rig.Definition.Bones.First(b => b.Role == chain[2]);
                var terminalRotation = restWorldRotations[chain[2]];
                end.rotation = terminalRotation;
                var supportOffset = end.TransformVector(endMapping.SupportOffset);
                var target = available && contact != null ? contact.WorldPoint - supportOffset : upper.position + ground.rotation * new Vector3(chain[0].ToString().StartsWith("Left") ? -.05f : .05f, -.08f, -.06f) * height;
                var frame = new JointFrame(upper.rotation, middle.rotation, upper.InverseTransformDirection(middle.position - upper.position).normalized, middle.InverseTransformDirection(end.position - middle.position).normalized);
                var mapping = rig.Definition.Bones.First(b => b.Role == chain[0]);
                // The calibrated reference frame keeps a profile correction meaningful after the pelvis is pitched into a low pose.
                var bend = restWorldRotations[chain[0]] * mapping.BendAxis;
                var solution = TwoSegmentSolver.Solve(new LimbGeometry(upper.position, Vector3.Distance(upper.position, middle.position), Vector3.Distance(middle.position, end.position), frame, mapping.FlexionLimits), new LimbTarget(target, bend, terminalRotation));
                upper.rotation = solution.UpperRotation;
                middle.rotation = solution.LowerRotation;
                end.rotation = solution.EndRotation;
                if (available && contact != null)
                    error = Mathf.Max(error, Vector3.Distance(end.TransformPoint(endMapping.SupportOffset), contact.WorldPoint) / height);
            }
            return error;
        }
        private static Transform CloneSkeleton(Transform source, Transform parent)
        {
            var clone = new GameObject(source.name).transform;
            clone.SetParent(parent, false);
            clone.localPosition = source.localPosition;
            clone.localRotation = source.localRotation;
            clone.localScale = source.localScale;
            if (parent == null)
            {
                clone.SetPositionAndRotation(source.position, source.rotation);
                clone.localScale = source.lossyScale;
            }
            foreach (Transform child in source)
                CloneSkeleton(child, clone);
            return clone;
        }
    }
}
