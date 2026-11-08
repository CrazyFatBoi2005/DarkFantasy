using NUnit.Framework;
namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactActionGateTests
    {
        [Test] public void NewFocusSupersedesOldCompletionAndTimesOut()
        {
            var gate = new ArtifactActionGate();
            Assert.IsTrue(gate.Begin("first", 10, 5));
            Assert.IsTrue(gate.Begin("second", 11, 10));
            gate.Complete("first"); Assert.IsTrue(gate.Blocked(16));
            Assert.IsFalse(gate.Blocked(21));
            gate.Complete("second"); Assert.IsFalse(gate.Blocked(11));
        }
        [Test] public void InvalidTimeoutDoesNotRemoveExistingLock()
        {
            var gate = new ArtifactActionGate(); gate.Begin("valid", 0, 10);
            Assert.IsFalse(gate.Begin("bad", 1, double.NaN)); Assert.IsTrue(gate.Blocked(2));
        }
    }
}
