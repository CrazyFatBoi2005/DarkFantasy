using System;
using System.Linq;
using UHPA.Editor.Profiles;
using UHPA.Anatomy;
using UHPA.Editor.Calibration;
using UnityEditor;
using UnityEngine;

namespace UHPA.Editor.Tools
{
    public static class LabProfileCalibration
    {
        private const string Profiles = "Assets/UHPAPlayground/Data/Profiles/";
        private static readonly string[] Bodies = { "GloomSprout", "zombie-rigged", "IndependentMannequin" };

        [MenuItem("UHPA/Profiles/Calibrate Lab Bodies (soles + arm clearance + crawl contacts)")]
        public static void CalibrateAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Lab profile calibration requires EditMode.");
            int count = 0;
            foreach (string body in Bodies)
            {
                string path = Profiles + body + "-candidate.asset";
                var record = AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(Profiles + body + "-candidate.review.asset");
                if (record == null || string.IsNullOrEmpty(record.SourceAssetPath))
                    throw new InvalidOperationException("Missing lab source record: " + body);
                RefreshVerifiedSource(record.SourceAssetPath, path);
                RequireSuccess(UHPAAuthoring.CalibrateSolePoints(record.SourceAssetPath, path), body);
                RequireSuccess(UHPAAuthoring.CalibrateArmClearance(record.SourceAssetPath, path), body);
                RequireSuccess(UHPAAuthoring.CalibrateCrawlContacts(record.SourceAssetPath, path), body);
                count++;
            }
            Debug.Log("[UHPA] Calibrated soles, arm clearance and crawl contacts for " + count + " lab candidate profiles; run fresh probes before acceptance.");
        }

        private static void RefreshVerifiedSource(string sourcePath, string profilePath)
        {
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(profilePath);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (definition == null || source == null)
                throw new InvalidOperationException("Missing lab source/profile: " + profilePath);
            var analysis = UHPAAuthoring.Analyze(sourcePath);
            if (analysis.Fingerprint == definition.Fingerprint)
                return;
            // Only this explicit lab refresh may acknowledge changed portable source
            // fingerprints, after checking that every approved semantic mapping survives.
            foreach (var mapping in definition.Bones)
                if (!analysis.Bones.Any(bone => bone.Path == mapping.Path))
                    throw new InvalidOperationException("Lab source no longer contains mapped bind evidence: " + mapping.Path);
            var instance = UnityEngine.Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                UHPAAuthoring.ApplyReferencePose(instance.transform, definition);
                if (!RigBinder.TryBind(instance.transform, definition, out _, out var validation))
                    throw new InvalidOperationException(string.Join("; ", validation.Issues.Select(issue => issue.Code + ": " + issue.Message)));
                using (var transaction = RigProfileStore.BeginCandidate(definition))
                {
                    transaction.Candidate.Configure(definition.Bones, analysis.Fingerprint,
                        "Lab calibration: verified existing mappings against current source bind evidence");
                    transaction.Candidate.name = definition.name;
                    EditorUtility.CopySerialized(transaction.Candidate, definition);
                    EditorUtility.SetDirty(definition);
                    AssetDatabase.SaveAssetIfDirty(definition);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        private static void RequireSuccess(AuthoringResult result, string body)
        {
            if (!result.Success)
                throw new InvalidOperationException(body + ": " + result.Status + ": " + string.Join("; ", result.Diagnostics));
        }
    }
}
