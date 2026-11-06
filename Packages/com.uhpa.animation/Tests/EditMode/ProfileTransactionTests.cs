using NUnit.Framework;
using UnityEngine;
using UHPA.Anatomy;
using UHPA.Editor.Calibration;
using UHPA.Editor.Profiles;
using UHPA.Diagnostics;
namespace UHPA.Tests
{
    public sealed class ProfileTransactionTests
    {
        private RigDefinition accepted;
        [SetUp]
        public void Setup()
        {
            accepted = ScriptableObject.CreateInstance<RigDefinition>();
            accepted.Configure(new[] { new BoneDefinition(BoneRole.Hips, "Hips", Vector3.zero, Quaternion.identity) }, "source-v1");
        }
        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(accepted);
        }
        [Test]
        public void InvalidCandidateDoesNotOverwriteAccepted()
        {
            string before = JsonUtility.ToJson(accepted);
            using (var tx = RigProfileStore.BeginCandidate(accepted))
            {
                Assert.That(tx.Validate(new RigProbeReport { Passed = false }).Valid, Is.False);
                Assert.Throws<System.InvalidOperationException>(() => tx.Accept("Reviewed"));
                Assert.That(JsonUtility.ToJson(accepted), Is.EqualTo(before));
            }
        }
        [Test]
        public void DiscardRestoresLastAccepted()
        {
            using (var tx = RigProfileStore.BeginCandidate(accepted))
            {
                tx.Candidate.Configure(new BoneDefinition[0], "bad");
                tx.Discard();
                Assert.That(accepted.Bones.Count, Is.EqualTo(1));
                Assert.Throws<System.ObjectDisposedException>(() => tx.Accept("Reviewed"));
            }
        }
        [Test]
        public void FingerprintMismatchRequiresRevalidation()
        {
            using (var tx = RigProfileStore.BeginCandidate(accepted))
            {
                var report = Report(tx.Candidate);
                Assert.That(tx.Validate(report).Valid, Is.True);
                tx.Candidate.Configure(tx.Candidate.Bones, "source-v2");
                Assert.Throws<System.InvalidOperationException>(() => tx.Accept("Reviewed"));
            }
        }
        [Test]
        public void PinnedManualValueSurvivesAIRevision()
        {
            accepted.PinRole(BoneRole.Hips, true);
            using (var tx = RigProfileStore.BeginCandidate(accepted))
            {
                tx.Candidate.Configure(new[] { new BoneDefinition(BoneRole.Hips, "Wrong", Vector3.zero, Quaternion.identity) }, "source-v1");
                Assert.That(tx.Candidate.Bones[0].Path, Is.EqualTo("Hips"));
            }
        }
        [Test]
        public void ChangedQualityValuesInvalidateAnOldProbeWithoutAVersionBump()
        {
            var limits = ScriptableObject.CreateInstance<RigQualityLimits>();
            try
            {
                using (var transaction = RigProfileStore.BeginCandidate(accepted))
                {
                    var report = Report(transaction.Candidate, limits);
                    Assert.That(transaction.Validate(report, limits).Valid, Is.True);
                    var serialized = new UnityEditor.SerializedObject(limits);
                    serialized.FindProperty("relativeContactError").floatValue *= .5f;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Assert.Throws<System.InvalidOperationException>(() => transaction.Accept("Reviewed"));
                }
            }
            finally { Object.DestroyImmediate(limits); }
        }

        private static RigProbeReport Report(RigDefinition definition, RigQualityLimits settings = null)
        {
            bool temporary = settings == null;
            if (temporary)
                settings = ScriptableObject.CreateInstance<RigQualityLimits>();
            try
            {
                return new RigProbeReport
                {
                    Passed = true,
                    Fingerprint = definition.Fingerprint,
                    ProfileRevision = definition.Revision,
                    ProfileDigest = RigProbeRunner.ProfileDigest(definition),
                    Attempts = 12,
                    QualityVersion = settings.Version,
                    QualityDigest = settings.Signature
                };
            }
            finally { if (temporary) Object.DestroyImmediate(settings); }
        }
    }
}
