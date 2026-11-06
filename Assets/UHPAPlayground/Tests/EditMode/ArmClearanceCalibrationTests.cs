using System;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    public sealed class ArmClearanceCalibrationTests
    {
        [TestCase("GloomSprout")]
        [TestCase("zombie-rigged")]
        [TestCase("IndependentMannequin")]
        public void CalibrationWritesOnlyThrowawayCandidateAndIncrementsRevision(string body)
        {
            string path = ArmClearancePlayModeSetup.Create(body, "Edit-" + Guid.NewGuid().ToString("N"));
            try
            {
                var profile = AssetDatabase.LoadAssetAtPath<RigDefinition>(path);
                Assert.That(profile.LeftArmClearance.BandHeights.Length, Is.EqualTo(8));
                Assert.That(profile.RightArmClearance.BandHeights.Length, Is.EqualTo(8));
            }
            finally { ArmClearancePlayModeSetup.Delete(path); }
        }
    }

    // The test runner invokes this in EditMode, before entering PlayMode. Runtime never sees a mesh calibration call.
    public sealed class ArmClearancePlayModeSetup : IPrebuildSetup, IPostBuildCleanup
    {
        public const string Generated = "Assets/UHPAPlayground/Tests/Generated";
        public static readonly string[] Bodies = { "GloomSprout", "zombie-rigged", "IndependentMannequin" };
        private const string OwnershipKey = "UHPA.ArmClearance.PlayMode.Owned";
        public void Setup()
        {
            foreach (string body in Bodies)
                Assert.That(AssetDatabase.LoadMainAssetAtPath(Path(body, "Play")), Is.Null, "Refusing to overwrite a test artifact.");
            SessionState.SetBool(OwnershipKey, true);
            try
            {
                foreach (string body in Bodies) Create(body, "Play");
            }
            catch { Cleanup(); throw; }
        }
        public void Cleanup()
        {
            if (!SessionState.GetBool(OwnershipKey, false)) return;
            foreach (string body in Bodies) Delete(Path(body, "Play"));
            SessionState.SetBool(OwnershipKey, false);
        }
        public static string Path(string body, string suffix) => Generated + "/ArmClearance-" + body + "-" + suffix + ".asset";
        public static string Create(string body, string suffix)
        {
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
            string path = Path(body, suffix);
            Assert.That(AssetDatabase.LoadMainAssetAtPath(path), Is.Null, "Refusing to overwrite an existing test artifact: " + path);
            const string profiles = "Assets/UHPAPlayground/Data/Profiles/";
            var original = AssetDatabase.LoadAssetAtPath<RigDefinition>(profiles + body + "-candidate.asset");
            var review = AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(profiles + body + "-candidate.review.asset");
            Assert.That(review, Is.Not.Null);
            string before = JsonUtility.ToJson(original);
            var candidate = TestAuthoringCandidates.CreateFresh(review.SourceAssetPath, original);
            try
            {
                AssetDatabase.CreateAsset(candidate, path);
                var sole = UHPAAuthoring.CalibrateSolePoints(review.SourceAssetPath, path);
                Assert.That(sole.Success, Is.True, string.Join("; ", sole.Diagnostics));
                int revision = candidate.Revision;
                var arms = UHPAAuthoring.CalibrateArmClearance(review.SourceAssetPath, path);
                Assert.That(arms.Success, Is.True, string.Join("; ", arms.Diagnostics));
                Assert.That(candidate.Revision, Is.EqualTo(revision + 1));
                Assert.That(JsonUtility.ToJson(original), Is.EqualTo(before), "Saved lab candidate must remain untouched.");
                Assert.That(AssetDatabase.LoadAssetAtPath<RigAuthoringRecord>(System.IO.Path.ChangeExtension(path, "review.asset")), Is.Null);
                return path;
            }
            catch
            {
                Delete(path);
                if (candidate != null && !EditorUtility.IsPersistent(candidate)) UnityEngine.Object.DestroyImmediate(candidate);
                throw;
            }
        }
        public static void Delete(string path)
        {
            AssetDatabase.DeleteAsset(System.IO.Path.ChangeExtension(path, "review.asset"));
            AssetDatabase.DeleteAsset(path);
        }
    }
}
