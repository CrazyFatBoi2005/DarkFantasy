using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UnityEditor;
using UnityEngine;
namespace UHPA.Editor.Analysis
{
    public static class RigAnalyzer
    {
        public static RigAnalysisReport Analyze(GameObject sourceModel)
        {
            if (sourceModel == null)
                throw new ArgumentNullException(nameof(sourceModel));
            var report = new RigAnalysisReport { SourceAssetPath = AssetDatabase.GetAssetPath(sourceModel), Fingerprint = RigFingerprint.Compute(sourceModel) };
            var root = sourceModel.transform;
            var world = new Dictionary<Transform, Matrix4x4>();
            foreach (var skin in sourceModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null)
                    continue;
                var poses = skin.sharedMesh.bindposes;
                for (int i = 0; i < Math.Min(skin.bones.Length, poses.Length); i++)
                    if (skin.bones[i] != null)
                    {
                        var candidate = skin.transform.localToWorldMatrix * poses[i].inverse;
                        if (world.TryGetValue(skin.bones[i], out var existing) && Vector3.Distance(existing.GetColumn(3), candidate.GetColumn(3)) > .001f)
                            report.Issues.Add(new RigValidationIssue("ambiguous-bind", "Meshes disagree about bind geometry.", path: AnimationUtility.CalculateTransformPath(skin.bones[i], root)));
                        else
                            world[skin.bones[i]] = candidate;
                    }
            }
            if (world.Count == 0)
                report.Issues.Add(new RigValidationIssue("no-bind-pose", "No valid skinned bind geometry is available."));
            var animator = sourceModel.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null && a.avatar.isValid && a.avatar.isHuman);
            report.HasHumanoidAvatar = animator != null;
            foreach (var pair in world)
            {
                var t = pair.Key;
                var scale = t.lossyScale;
                var matrix = pair.Value;
                // Remove root rotation but keep metric scale; InverseTransformPoint would erase instance scale.
                Vector3 position = Quaternion.Inverse(root.rotation) * ((Vector3)matrix.GetColumn(3) - root.position);
                Quaternion rotation = Quaternion.Inverse(root.rotation) * matrix.rotation;
                string path = AnimationUtility.CalculateTransformPath(t, root);
                report.Bones.Add(new RigBoneEvidence { Path = path, ParentPath = t.parent != null ? AnimationUtility.CalculateTransformPath(t.parent, root) : "", Name = t.name, GeometrySource = "mesh-bind-pose", BindPosition = position, BindRotation = rotation, Scale = scale });
                if (scale.x <= 0 || scale.y <= 0 || scale.z <= 0)
                    report.Issues.Add(new RigValidationIssue("negative-scale", "Negative or zero scale needs explicit treatment.", path: path));
                else if (Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)) / Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z)) > 1.01f)
                    report.Issues.Add(new RigValidationIssue("nonuniform-scale", "Nonuniform scale can distort joint frames.", path: path, error: false));
                foreach (BoneRole role in Enum.GetValues(typeof(BoneRole)))
                {
                    Transform avatarBone = null;
                    if (animator != null && Enum.TryParse(role.ToString(), out HumanBodyBones human))
                        avatarBone = animator.GetBoneTransform(human);
                    if (avatarBone == t)
                        report.Candidates.Add(new RigRoleCandidate { Role = role, Path = path, Evidence = "Humanoid Avatar mapping; verify geometry with a probe.", Confidence = .95f });
                    else if (Normalize(t.name).EndsWith(Normalize(role.ToString()), StringComparison.Ordinal))
                        report.Candidates.Add(new RigRoleCandidate { Role = role, Path = path, Evidence = "Name suffix hint only; not an accepted mapping.", Confidence = .55f });
                }
            }
            foreach (var ambiguous in report.Candidates.GroupBy(c => c.Role).Where(g => g.Count() > 1))
                report.Issues.Add(new RigValidationIssue("ambiguous-role", "Multiple candidates need explicit calibration.", ambiguous.Key, error: false));
            return report;
        }
        private static string Normalize(string value) => new string(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }
}
