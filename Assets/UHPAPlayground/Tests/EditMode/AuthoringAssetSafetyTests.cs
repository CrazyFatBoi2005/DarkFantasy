using System;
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
            var candidate = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/UHPAPlayground/Data/Profiles/GloomSprout-candidate.asset"));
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
            var candidate = UnityEngine.Object.Instantiate(original);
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
            var candidate = UnityEngine.Object.Instantiate(original);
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
}
