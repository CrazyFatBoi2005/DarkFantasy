using System.Collections.Generic;
using UnityEngine;
namespace UHPA.Anatomy
{
    public static class RigBinder
    {
        public static bool TryBind(Transform root, RigDefinition definition, out RigBinding binding, out RigValidationReport report)
        {
            binding = null;
            report = new RigValidationReport();
            if (root == null || definition == null)
            {
                report.Add("missing-input", "Root and definition are required.");
                return false;
            }
            if (definition.SchemaVersion != UHPAVersion.ProfileSchema)
                report.Add("schema", "Unsupported profile schema.");
            var resolved = new Dictionary<BoneRole, Transform>();
            var seen = new HashSet<BoneRole>();
            var transforms = new HashSet<Transform>();
            foreach (var bone in definition.Bones)
            {
                if (bone == null)
                {
                    report.Add("null-bone", "Null mapping.");
                    continue;
                }
                if (!seen.Add(bone.Role))
                {
                    report.Add("duplicate-role", "Each role must occur once.", bone.Role, bone.Path);
                    continue;
                }
                if (bone.Path == null || bone.Path.StartsWith("/") || bone.Path.Contains(".."))
                {
                    report.Add("invalid-path", "Use a relative transform path.", bone.Role, bone.Path);
                    continue;
                }
                var target = bone.Path.Length == 0 ? root : root.Find(bone.Path);
                if (target == null)
                {
                    report.Add("missing-path", "Mapped transform was not found.", bone.Role, bone.Path);
                    continue;
                }
                if (!transforms.Add(target))
                    report.Add("duplicate-transform", "Different anatomical joints cannot share one transform.", bone.Role, bone.Path);
                if (target.lossyScale.x <= 0 || target.lossyScale.y <= 0 || target.lossyScale.z <= 0)
                    report.Add("invalid-scale", "Negative or zero scale needs explicit repair outside UHPA.", bone.Role, bone.Path);
                if (bone.PrimaryAxis.sqrMagnitude < .9f || bone.BendAxis.sqrMagnitude < .9f)
                    report.Add("invalid-axis", "Calibration axes must be normalized and nonzero.", bone.Role, bone.Path);
                resolved[bone.Role] = target;
            }
            foreach (var role in RigDefinition.RequiredRoles)
                if (!resolved.ContainsKey(role))
                    report.Add("missing-required", "Missing required anatomical role.", role);
            var chains = new[] { new[] { BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot }, new[] { BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot }, new[] { BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand }, new[] { BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand } };
            foreach (var chain in chains)
                for (int i = 0; i < 2; i++)
                    if (resolved.TryGetValue(chain[i], out var a) && resolved.TryGetValue(chain[i + 1], out var b))
                    {
                        if (Vector3.Distance(a.position, b.position) < .00001f)
                            report.Add("zero-segment", "Two joints have coincident positions.", chain[i + 1]);
                        if (!b.IsChildOf(a))
                            report.Add("broken-chain", "The next joint must descend from its anatomical parent; helper bones are allowed.", chain[i + 1]);
                    }
            if (!report.Valid)
                return false;
            binding = new RigBinding(root, definition, resolved);
            return true;
        }
    }
}
