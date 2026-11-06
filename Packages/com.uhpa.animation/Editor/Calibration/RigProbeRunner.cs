using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UHPA.Anatomy;
using UHPA.Diagnostics;
using UHPA.Solvers;
using UnityEngine;
namespace UHPA.Editor.Calibration
{
    public static class RigProbeRunner
    {
        public static string ProfileDigest(RigDefinition definition)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(JsonUtility.ToJson(definition))));
        }
        public static RigProbeReport Run(RigBinding binding, RigProbeSettings settings)
        {
            if (binding == null || settings == null)
                throw new ArgumentNullException();
            var report = new RigProbeReport { Fingerprint = binding.Definition.Fingerprint, ProfileRevision = binding.Definition.Revision, ProfileDigest = ProfileDigest(binding.Definition), Status = "incomplete" };
            if (settings.CancelRequested)
            {
                report.Cancelled = true;
                report.Status = "cancelled";
                return report;
            }
            if (settings.AttemptBudget <= 0)
            {
                report.Diagnostics.Add("Probe budget exhausted before starting.");
                return report;
            }
            if (settings.RelativeOffset < 0 || settings.RelativeOffset > .05f || float.IsNaN(settings.RelativeOffset))
            {
                report.Diagnostics.Add("Safe probe offset must be within 0–5% of body height.");
                return report;
            }
            var limits = settings.Limits;
            bool temporary = limits == null;
            if (temporary)
                limits = ScriptableObject.CreateInstance<RigQualityLimits>();
            report.QualityVersion = limits.Version;
            report.QualityDigest = limits.Signature;
            var transforms = binding.Root.GetComponentsInChildren<Transform>(true);
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var animators = binding.Root.GetComponentsInChildren<Animator>(true);
            var animationEnabled = animators.Select(a => a.enabled).ToArray();
            var chains = new[] { new[] { BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot }, new[] { BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot }, new[] { BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand }, new[] { BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand } };
            int completeChains = 0;
            try
            {
                foreach (var animator in animators)
                    animator.enabled = false;
                foreach (var chain in chains)
                {
                    var upper = binding[chain[0]];
                    var middle = binding[chain[1]];
                    var end = binding[chain[2]];
                    if (upper == null || middle == null || end == null)
                    {
                        report.Diagnostics.Add("Missing chain " + chain[0]);
                        continue;
                    }
                    float a = Vector3.Distance(upper.position, middle.position), b = Vector3.Distance(middle.position, end.position);
                    var baseline = end.position;
                    var primary = upper.InverseTransformDirection(middle.position - upper.position).normalized;
                    var secondary = middle.InverseTransformDirection(end.position - middle.position).normalized;
                    var frame = new JointFrame(upper.rotation, middle.rotation, primary, secondary);
                    var mapping = binding.Definition.Bones.FirstOrDefault(m => m.Role == chain[0]);
                    var bend = mapping != null ? upper.TransformDirection(mapping.BendAxis) : binding.Root.forward;
                    bool complete = true;
                    for (int i = 0; i < 3; i++)
                    {
                        if (report.Attempts >= settings.AttemptBudget)
                        {
                            complete = false;
                            break;
                        }
                        var offset = binding.Root.right * ((i - 1) * settings.RelativeOffset * Mathf.Max(binding.Height, a + b));
                        var target = upper.position + (baseline - upper.position) * .9f + offset;
                        var geometry = new LimbGeometry(upper.position, a, b, frame, mapping?.FlexionLimits ?? new Vector2(0, 155));
                        var solution = TwoSegmentSolver.Solve(geometry, new LimbTarget(target, bend, end.rotation));
                        upper.rotation = solution.UpperRotation;
                        middle.rotation = solution.LowerRotation;
                        end.rotation = solution.EndRotation;
                        float segment = Mathf.Max(Mathf.Abs(Vector3.Distance(upper.position, middle.position) - a) / a, Mathf.Abs(Vector3.Distance(middle.position, end.position) - b) / b);
                        float contact = Vector3.Distance(end.position, target) / Mathf.Max(binding.Height, a + b);
                        report.Attempts++;
                        report.MaxSegmentRelativeError = Mathf.Max(report.MaxSegmentRelativeError, segment);
                        report.MaxContactRelativeError = Mathf.Max(report.MaxContactRelativeError, contact);
                        report.Measurements.Add(new RigProbeMeasurement { Limb = chain[0], SegmentRelativeError = segment, ContactRelativeError = contact, Unreachable = solution.Unreachable });
                        // Each target starts from the same pose, so a previous probe cannot bias calibration.
                        for (int j = 0; j < transforms.Length; j++)
                        {
                            transforms[j].localPosition = positions[j];
                            transforms[j].localRotation = rotations[j];
                        }
                    }
                    if (complete)
                        completeChains++;
                }
                report.Passed = completeChains == 4 && report.MaxSegmentRelativeError <= limits.RelativeSegmentError && report.MaxContactRelativeError <= limits.RelativeContactError;
                report.Status = report.Passed ? "passed" : "failed";
                if (!report.Passed)
                    report.Diagnostics.Add("Incomplete chain coverage, exhausted budget, or frozen quality limit exceeded.");
            }
            catch (Exception e) { report.Status = "failed"; report.Diagnostics.Add(e.GetType().Name + ": " + e.Message); }
            finally
            {
                for (int i = 0; i < transforms.Length; i++)
                    if (transforms[i] != null)
                    {
                        transforms[i].localPosition = positions[i];
                        transforms[i].localRotation = rotations[i];
                    }
                for (int i = 0; i < animators.Length; i++)
                    if (animators[i] != null)
                        animators[i].enabled = animationEnabled[i];
                if (temporary)
                    UnityEngine.Object.DestroyImmediate(limits);
            }
            return report;
        }
    }
}
