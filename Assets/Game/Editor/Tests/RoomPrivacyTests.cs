using DarkFantasy.Net;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public class RoomPrivacyTests
    {
        [TestCase("7QX441", true, "******")]
        [TestCase("7QX441", false, "7QX441")]
        [TestCase("", true, "")]
        [TestCase(null, true, "")]
        public void CredentialVisibility(string code, bool hidden, string expected) =>
            Assert.That(RoomPrivacy.Display(code, hidden), Is.EqualTo(expected));

        [Test]
        public void RedactsEveryOccurrenceIgnoringCaseAndKeepsNonsecretStatus()
        {
            Assert.That(RoomPrivacy.Redact("joined ab12; AB12 copied; room ZX99", true, "AB12", "ZX99"),
                Is.EqualTo("joined ******; ****** copied; room ******"));
        }
        [Test]
        public void DisabledPrivacyLeavesStatusIntact() =>
            Assert.That(RoomPrivacy.Redact("joined AB12", false, "AB12"), Is.EqualTo("joined AB12"));
        [TestCase("failed allocation: SECRET-OLD", "connection unavailable")]
        [TestCase("hosting", "hosting")]
        [TestCase("joining…", "joining…")]
        public void OldSdkFailuresCannotLeakAfterEnablingPrivacy(string status, string expected) =>
            Assert.That(RoomPrivacy.SafeStatus(status), Is.EqualTo(expected));

        [Test]
        public void MissingAndMaskLikeSecretsCannotLoopForever()
        {
            Assert.That(RoomPrivacy.Redact(null, true, ""), Is.EqualTo(""));
            Assert.That(RoomPrivacy.Redact("******", true, "******"), Is.EqualTo("******"));
        }
    }
}
