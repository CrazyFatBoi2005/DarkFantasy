using NUnit.Framework;
using UHPA.Editor.Tools;
namespace UHPA.Tests
{
    public sealed class AuthoringWorkflowTests
    {
        [Test]
        public void RequestCannotTargetSourceModelForWriting()
        {
            Assert.That(UHPAAuthoring.IsSafeProfilePath("Assets/Models/Hero.prefab", "Assets/Models/Hero.asset"), Is.False);
            Assert.That(UHPAAuthoring.IsSafeProfilePath("Assets/Models/Hero.prefab", "Assets/UHPAProfiles/Hero.asset"), Is.True);
            Assert.That(UHPAAuthoring.IsSafeProfilePath("Assets/Models/Hero.prefab", "Assets/UHPAProfiles/../../outside.asset"), Is.False);
        }
        [Test]
        public void CannotAcceptWithoutCurrentProbeReport()
        {
            var result = UHPAAuthoring.Accept("Assets/UHPAMissing.asset", "Reviewed");
            Assert.That(result.Success, Is.False);
            Assert.That(result.NextOperation, Is.Not.EqualTo("accepted"));
        }
        [Test]
        public void CandidateFailureStopsWithinAttemptBudget()
        {
            var result = UHPAAuthoring.Execute(new AuthoringRequest { SourceAssetPath = "Assets/Absent.prefab", CandidateProfilePath = "Assets/UHPAProfiles/Candidate.asset", AttemptBudget = 3 });
            Assert.That(result.Success, Is.False);
            Assert.That(result.Attempts, Is.LessThanOrEqualTo(3));
            Assert.That(result.Diagnostics.Count, Is.GreaterThan(0));
        }
    }
}
