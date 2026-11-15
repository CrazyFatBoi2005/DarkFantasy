using System;
using System.IO;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Editor.Analysis;
using UHPA.Editor.Calibration;
using UHPA.Editor.Profiles;
using UnityEditor;
using UnityEngine;
namespace UHPA.Editor.Tools
{
    public static class UHPAAuthoring
    {
        public static RigAnalysisReport Analyze(string sourceAssetPath)
        {
            RequireEditor();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(sourceAssetPath);
            if (model == null)
                throw new ArgumentException("Source model not found.");
            return RigAnalyzer.Analyze(model);
        }
        public static AuthoringResult CalibrateGeometry(string sourceAssetPath, string candidateProfilePath)
        {
            var result = ApplyCandidate(sourceAssetPath, candidateProfilePath);
            if (!result.Success)
                return result;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourceAssetPath);
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(candidateProfilePath);
            var instance = UnityEngine.Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                ApplyReferencePose(instance.transform, definition);
                RigBinder.TryBind(instance.transform, definition, out var binding, out _);
                var calibration = RigContactCalibration.Calibrate(binding);
                result.Diagnostics.AddRange(calibration.Diagnostics);
                if (!calibration.Success)
                {
                    result.Success = false;
                    result.Status = "geometry-rejected";
                    return result;
                }
                definition.Configure(calibration.Bones, definition.Fingerprint, "Mapped anatomy; contact/head geometry: " + calibration.HeadSource);
                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssetIfDirty(definition);
                result.Status = "geometry-calibrated";
                result.NextOperation = "run-probes";
                return result;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
        public static AuthoringResult CalibrateSolePoints(string prefabPath, string profilePath)
        {
            var result = ApplyCandidate(prefabPath, profilePath);
            if (!result.Success)
                return result;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(profilePath);
            var instance = UnityEngine.Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var calibration = SolePointCalibrator.Calibrate(instance, definition);
                result.Diagnostics.AddRange(calibration.Warnings);
                if (!calibration.Success)
                {
                    result.Success = false;
                    result.Status = "sole-rejected";
                    return result;
                }
                // Configure preserves pinned mappings and increments revision. Existing
                // probe digests then become stale, requiring fresh probes before Accept.
                using (var transaction = RigProfileStore.BeginCandidate(definition))
                {
                    var mappings = definition.Bones.Select(bone =>
                    {
                        var foot = calibration.Feet.FirstOrDefault(entry => entry.Role == bone.Role);
                        if (foot != null && definition.PinnedRoles.Contains(bone.Role))
                            result.Diagnostics.Add(bone.Role + ": pinned sole points preserved.");
                        return foot == null ? bone.Copy() : bone.WithSolePoints(foot.Points);
                    }).ToArray();
                    transaction.Candidate.Configure(mappings, definition.Fingerprint, "Offline sole mesh calibration: Heel, Toe, Inner, Outer");
                    transaction.Candidate.name = definition.name;
                    EditorUtility.CopySerialized(transaction.Candidate, definition);
                    EditorUtility.SetDirty(definition);
                    AssetDatabase.SaveAssetIfDirty(definition);
                }
                result.Status = "sole-calibrated";
                result.NextOperation = "run-probes";
                result.ReportPaths.Add(profilePath);
                return result;
            }
            catch (Exception e)
            {
                result.Success = false;
                result.Status = "sole-rejected";
                result.Diagnostics.Add(e.Message);
                return result;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
        public static AuthoringResult CalibrateArmClearance(string prefabPath, string profilePath)
        {
            var result = ApplyCandidate(prefabPath, profilePath);
            if (!result.Success)
                return result;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(profilePath);
            var instance = UnityEngine.Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var calibration = ArmClearanceCalibrator.Calibrate(instance, definition);
                result.Diagnostics.AddRange(calibration.Warnings);
                if (!calibration.Success)
                    throw new InvalidOperationException("No complete arm silhouette could be calibrated.");
                using (var transaction = RigProfileStore.BeginCandidate(definition))
                {
                    transaction.Candidate.SetArmClearance(calibration.Left, calibration.Right);
                    transaction.Candidate.name = definition.name;
                    EditorUtility.CopySerialized(transaction.Candidate, definition);
                    EditorUtility.SetDirty(definition);
                    AssetDatabase.SaveAssetIfDirty(definition);
                }
                result.Status = "arm-clearance-calibrated";
                result.NextOperation = "run-probes";
                result.ReportPaths.Add(profilePath);
                return result;
            }
            catch (Exception e)
            {
                result.Success = false;
                result.Status = "arm-clearance-rejected";
                result.Diagnostics.Add(e.Message);
                return result;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
        public static AuthoringResult CalibrateCrawlContacts(string prefabPath, string profilePath)
        {
            var result = ApplyCandidate(prefabPath, profilePath);
            if (!result.Success)
                return result;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(profilePath);
            var instance = UnityEngine.Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var calibration = CrawlContactCalibrator.Calibrate(instance, definition);
                result.Diagnostics.AddRange(calibration.Warnings);
                if (!calibration.Success)
                    throw new InvalidOperationException("Crawl contact depths could not be calibrated.");
                using (var transaction = RigProfileStore.BeginCandidate(definition))
                {
                    transaction.Candidate.SetCrawlContactDepths(calibration.Depths, calibration.AnkleHeights);
                    transaction.Candidate.name = definition.name;
                    EditorUtility.CopySerialized(transaction.Candidate, definition);
                    EditorUtility.SetDirty(definition);
                    AssetDatabase.SaveAssetIfDirty(definition);
                }
                result.Status = "crawl-contacts-calibrated";
                result.NextOperation = "run-probes";
                result.ReportPaths.Add(profilePath);
                return result;
            }
            catch (Exception e)
            {
                result.Success = false;
                result.Status = "crawl-contacts-rejected";
                result.Diagnostics.Add(e.Message);
                return result;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
        public static bool IsSafeProfilePath(string sourceAssetPath, string outputPath)
        {
            if (string.IsNullOrWhiteSpace(sourceAssetPath) || string.IsNullOrWhiteSpace(outputPath) || !outputPath.StartsWith("Assets/", StringComparison.Ordinal) || outputPath.Contains("..") || outputPath.Contains('\\') || Path.GetExtension(outputPath) != ".asset")
                return false;
            var sourceFolder = Path.GetDirectoryName(sourceAssetPath)?.Replace('\\', '/');
            return !string.IsNullOrEmpty(sourceFolder) && !outputPath.StartsWith(sourceFolder + "/", StringComparison.OrdinalIgnoreCase);
        }
        public static AuthoringResult ApplyCandidate(string sourceAssetPath, string candidateProfilePath)
        {
            var result = new AuthoringResult();
            try
            {
                RequireEditor();
                if (!IsSafeProfilePath(sourceAssetPath, candidateProfilePath))
                    throw new InvalidOperationException("Profile writes must target a separate Assets folder, never the source model folder.");
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourceAssetPath);
                var candidate = AssetDatabase.LoadAssetAtPath<RigDefinition>(candidateProfilePath);
                if (source == null || candidate == null)
                    throw new ArgumentException("Source model and candidate profile must exist.");
                if (RigFingerprint.Compute(source) != candidate.Fingerprint)
                    throw new InvalidOperationException("Source fingerprint changed; analyze and calibrate again.");
                var instance = UnityEngine.Object.Instantiate(source);
                instance.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    ApplyReferencePose(instance.transform, candidate);
                    if (!RigBinder.TryBind(instance.transform, candidate, out _, out var validation))
                        throw new InvalidOperationException(string.Join("; ", validation.Issues.Select(i => i.Code + ": " + i.Role + " " + i.Message)));
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
                result.CheckedInputs.Add(sourceAssetPath);
                result.CheckedInputs.Add(candidateProfilePath);
                result.Success = true;
                result.Status = "bound-candidate";
                result.NextOperation = "run-probes";
            }
            catch (Exception e) { result.Diagnostics.Add(e.Message); }
            return result;
        }
        public static RigProbeReport RunProbes(string sourceAssetPath, string candidateProfilePath, RigProbeSettings settings)
        {
            var bindingCheck = ApplyCandidate(sourceAssetPath, candidateProfilePath);
            if (!bindingCheck.Success)
                return new RigProbeReport { Status = "rejected", Diagnostics = bindingCheck.Diagnostics };
            if (settings == null || settings.AttemptBudget < 1 || settings.AttemptBudget > 48)
                return new RigProbeReport { Status = "rejected", Diagnostics = { "Attempt budget must be within 1–48." } };
            if (settings.Limits != null && !EditorUtility.IsPersistent(settings.Limits))
                return new RigProbeReport { Status = "rejected", Diagnostics = { "Save custom quality limits as an asset before a persistent authoring probe." } };
            string recordPath = RecordPath(candidateProfilePath);
            var existingRecord = AssetDatabase.LoadMainAssetAtPath(recordPath);
            if ((existingRecord != null && !(existingRecord is RigAuthoringRecord)) || (existingRecord == null && File.Exists(recordPath)))
                return new RigProbeReport { Status = "rejected", Diagnostics = { "Review path is occupied by another asset; nothing was overwritten: " + recordPath } };
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourceAssetPath);
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(candidateProfilePath);
            if (!definition.Bones.Any(b => b.Role == BoneRole.Head && b.PhysicsRadius > 0))
                return new RigProbeReport { Status = "rejected", Diagnostics = { "CalibrateGeometry must save a reviewed head volume before persistent probes." } };
            var instance = UnityEngine.Object.Instantiate(source);
            instance.hideFlags = HideFlags.HideAndDontSave;
            RigProbeReport report;
            try
            {
                ApplyReferencePose(instance.transform, definition);
                RigBinder.TryBind(instance.transform, definition, out var binding, out _);
                report = RigProbeRunner.Run(binding, settings);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
            var record = existingRecord as RigAuthoringRecord;
            if (record == null)
            {
                record = ScriptableObject.CreateInstance<RigAuthoringRecord>();
                AssetDatabase.CreateAsset(record, recordPath);
            }
            record.RecordProbe(sourceAssetPath, candidateProfilePath, report, Guid.NewGuid().ToString("N"), settings.Limits);
            EditorUtility.SetDirty(record);
            AssetDatabase.SaveAssetIfDirty(record);
            return report;
        }
        public static RigProfileReview Compare(string acceptedProfilePath, string candidateProfilePath)
        {
            RequireEditor();
            return RigProfileReview.Compare(AssetDatabase.LoadAssetAtPath<RigDefinition>(acceptedProfilePath), AssetDatabase.LoadAssetAtPath<RigDefinition>(candidateProfilePath));
        }
        public static AuthoringResult Accept(string candidateProfilePath, string reviewNote)
        {
            var result = new AuthoringResult();
            try
            {
                RequireEditor();
                var record = AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(RecordPath(candidateProfilePath));
                if (record == null || record.Report == null)
                    throw new InvalidOperationException("No persisted probe report; run current probes first.");
                if (!string.IsNullOrEmpty(record.AcceptedPath))
                    throw new InvalidOperationException("This probe was already accepted; create or probe a new candidate.");
                if (record.RequiresExplicitLimits && record.Limits == null)
                    throw new InvalidOperationException("The explicit quality limits asset is missing; run probes with a valid policy again.");
                var check = ApplyCandidate(record.SourceAssetPath, candidateProfilePath);
                if (!check.Success)
                    throw new InvalidOperationException(string.Join("; ", check.Diagnostics));
                var candidate = AssetDatabase.LoadAssetAtPath<RigDefinition>(candidateProfilePath);
                using (var transaction = RigProfileStore.BeginCandidate(candidate))
                {
                    if (!transaction.Validate(record.Report, record.Limits).Valid)
                        throw new InvalidOperationException("Probe is failed, incomplete, or stale.");
                    var accepted = transaction.Accept(reviewNote);
                    string path = AssetDatabase.GenerateUniqueAssetPath(candidateProfilePath.Substring(0, candidateProfilePath.Length - 6) + "-accepted.asset");
                    AssetDatabase.CreateAsset(accepted, path);
                    record.RecordAcceptance(path, reviewNote);
                    EditorUtility.SetDirty(record);
                    AssetDatabase.SaveAssetIfDirty(record);
                    result.Success = true;
                    result.Status = "accepted-version";
                    result.NextOperation = "compare-in-lab";
                    result.ReportPaths.Add(path);
                    result.ReportPaths.Add(RecordPath(candidateProfilePath));
                    result.CheckedInputs.Add(record.SourceAssetPath);
                }
            }
            catch (Exception e) { result.Diagnostics.Add(e.Message); }
            return result;
        }
        public static AuthoringResult Execute(AuthoringRequest request)
        {
            if (request == null)
                return new AuthoringResult { Diagnostics = { "Request is required." } };
            var result = ApplyCandidate(request.SourceAssetPath, request.CandidateProfilePath);
            if (!result.Success)
                return result;
            var probe = RunProbes(request.SourceAssetPath, request.CandidateProfilePath, new RigProbeSettings { AttemptBudget = request.AttemptBudget });
            result.Success = probe.Passed;
            result.Attempts = probe.Attempts;
            result.Status = probe.Status;
            result.Diagnostics.AddRange(probe.Diagnostics);
            result.NextOperation = probe.Passed ? "review-and-confirm" : "revise-candidate";
            result.ReportPaths.Add(RecordPath(request.CandidateProfilePath));
            return result;
        }
        public static void ApplyReferencePose(Transform instanceRoot, RigDefinition definition)
        {
            if (EditorUtility.IsPersistent(instanceRoot))
                throw new InvalidOperationException("Reference pose can only be applied to an instance.");
            foreach (var animator in instanceRoot.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            foreach (var bone in definition.Bones.OrderBy(b => b.Path.Count(c => c == '/')))
            {
                var t = bone.Path.Length == 0 ? instanceRoot : instanceRoot.Find(bone.Path);
                if (t == null)
                    continue;
                t.localPosition = bone.RestPosition;
                t.localRotation = bone.RestRotation;
            }
        }
        private static string RecordPath(string candidate) => Path.ChangeExtension(candidate, "review.asset").Replace('\\', '/');
        private static void RequireEditor()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Authoring is disabled during Play mode.");
        }
    }
}
