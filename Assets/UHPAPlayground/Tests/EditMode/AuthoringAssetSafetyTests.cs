using System;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Editor.Calibration;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEngine;

namespace UHPA.Playground.Tests
{
    public sealed class AuthoringAssetSafetyTests
    {
        [Test]
        public void DeletedExplicitLimitsCannotBeReplacedWithImplicitDefaults()
        {
            const string folder = "Assets/UHPAPlayground/Tests/Generated";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            string path = folder + "/DeletedLimits-" + Guid.NewGuid().ToString("N") + ".asset";
            string limitsPath = System.IO.Path.ChangeExtension(path, "limits.asset");
            var candidate = TestAuthoringCandidates.CreateFresh("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab",
                AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/UHPAPlayground/Data/Profiles/GloomSprout-candidate.asset"));
            string acceptedPath = null;
            try
            {
                AssetDatabase.CreateAsset(candidate, path);
                var limits = ScriptableObject.CreateInstance<UHPA.Diagnostics.RigQualityLimits>();
                AssetDatabase.CreateAsset(limits, limitsPath);
                var probes = UHPAAuthoring.RunProbes("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", path, new RigProbeSettings { Limits = limits });
                Assert.That(probes.Passed, Is.True);
                AssetDatabase.DeleteAsset(limitsPath);
                var result = UHPAAuthoring.Accept(path, "Deleted explicit asset regression.");
                if (result.Success)
                    acceptedPath = result.ReportPaths[0];
                Assert.That(result.Success, Is.False, "Deleted explicit quality policy was silently replaced by defaults.");
            }
            finally
            {
                if (acceptedPath != null)
                    AssetDatabase.DeleteAsset(acceptedPath);
                AssetDatabase.DeleteAsset(System.IO.Path.ChangeExtension(path, "review.asset"));
                AssetDatabase.DeleteAsset(limitsPath);
                AssetDatabase.DeleteAsset(path);
            }
        }
        [Test]
        public void CurrentProbesCanCreateASeparateAcceptedVersion()
        {
            const string folder = "Assets/UHPAPlayground/Tests/Generated";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            string path = folder + "/Accept-" + Guid.NewGuid().ToString("N") + ".asset";
            string acceptedPath = null;
            var original = AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/UHPAPlayground/Data/Profiles/GloomSprout-candidate.asset");
            var candidate = TestAuthoringCandidates.CreateFresh("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", original);
            try
            {
                AssetDatabase.CreateAsset(candidate, path);
                string before = JsonUtility.ToJson(candidate);
                var probes = UHPAAuthoring.RunProbes("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", path,
                    new RigProbeSettings { Limits = AssetDatabase.LoadAssetAtPath<UHPA.Diagnostics.RigQualityLimits>("Assets/UHPAPlayground/Data/Profiles/QualityLimits-v1.asset") });
                Assert.That(probes.Passed, Is.True);
                var result = UHPAAuthoring.Accept(path, "Automated API test on a throwaway candidate; no human visual approval implied.");
                Assert.That(result.Success, Is.True, string.Join("; ", result.Diagnostics));
                acceptedPath = result.ReportPaths[0];
                Assert.That(acceptedPath, Does.StartWith(folder + "/Accept-"));
                Assert.That(AssetDatabase.LoadAssetAtPath<RigDefinition>(acceptedPath), Is.Not.Null);
                Assert.That(JsonUtility.ToJson(candidate), Is.EqualTo(before));
            }
            finally
            {
                if (acceptedPath != null && acceptedPath.StartsWith(folder + "/Accept-", StringComparison.Ordinal))
                    AssetDatabase.DeleteAsset(acceptedPath);
                AssetDatabase.DeleteAsset(System.IO.Path.ChangeExtension(path, "review.asset"));
                AssetDatabase.DeleteAsset(path);
            }
        }
        [Test]
        public void ExistingWrongTypeReviewAssetIsPreserved()
        {
            const string folder = "Assets/UHPAPlayground/Tests/Generated";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            string candidatePath = folder + "/Collision-" + Guid.NewGuid().ToString("N") + ".asset";
            string sidecarPath = System.IO.Path.ChangeExtension(candidatePath, "review.asset");
            var original = AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/UHPAPlayground/Data/Profiles/GloomSprout-candidate.asset");
            var candidate = TestAuthoringCandidates.CreateFresh("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", original);
            var sentinel = ScriptableObject.CreateInstance<RigDefinition>();
            try
            {
                AssetDatabase.CreateAsset(candidate, candidatePath);
                AssetDatabase.CreateAsset(sentinel, sidecarPath);
                string guid = AssetDatabase.AssetPathToGUID(sidecarPath);
                var report = UHPAAuthoring.RunProbes("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab", candidatePath, new RigProbeSettings());
                Assert.That(report.Status, Is.EqualTo("rejected"));
                Assert.That(AssetDatabase.LoadAssetAtPath<RigDefinition>(sidecarPath), Is.Not.Null);
                Assert.That(AssetDatabase.AssetPathToGUID(sidecarPath), Is.EqualTo(guid));
            }
            finally { AssetDatabase.DeleteAsset(candidatePath); AssetDatabase.DeleteAsset(sidecarPath); }
        }
    }
    internal static class TestAuthoringCandidates
    {
        internal static RigDefinition CreateFresh(string sourcePath, RigDefinition original)
        {
            Assert.That(original, Is.Not.Null, "Explicit fixture mappings must exist.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            Assert.That(source, Is.Not.Null, sourcePath);
            var analysis = UHPAAuthoring.Analyze(sourcePath);
            Assert.That(analysis.Fingerprint, Is.Not.Null.And.Not.Empty);
            Assert.That(analysis.Bones, Is.Not.Empty, "Current source must provide bind-pose evidence.");
            foreach (var mapping in original.Bones)
            {
                Assert.That(analysis.Bones.Any(bone => bone.Path == mapping.Path), Is.True,
                    sourcePath + " lacks current bind evidence for " + mapping.Role + " at " + mapping.Path);
                Assert.That(mapping.Path.Length == 0 ? source.transform : source.transform.Find(mapping.Path), Is.Not.Null,
                    sourcePath + " lacks explicit mapped path " + mapping.Path);
            }
            string originalJson = JsonUtility.ToJson(original);
            var instance = UnityEngine.Object.Instantiate(source);
            RigDefinition candidate = null;
            try
            {
                UHPAAuthoring.ApplyReferencePose(instance.transform, original);
                Assert.That(RigBinder.TryBind(instance.transform, original, out _, out _), Is.True,
                    "Existing explicit mappings must still bind to the current source.");
                candidate = UnityEngine.Object.Instantiate(original);
                // Only a throwaway candidate gets the freshly analyzed fingerprint. Existing
                // role decisions, contact offsets and collision calibration stay explicit.
                candidate.Configure(original.Bones.Select(bone => bone.Copy()), analysis.Fingerprint,
                    "Test candidate from current analysis and verified explicit fixture mappings");
                Assert.That(JsonUtility.ToJson(original), Is.EqualTo(originalJson));
                return candidate;
            }
            catch
            {
                if (candidate != null)
                    UnityEngine.Object.DestroyImmediate(candidate);
                throw;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
    }

}
