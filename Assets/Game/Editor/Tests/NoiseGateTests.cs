using NUnit.Framework;
using DarkFantasy.Noise;
namespace DarkFantasy.EditorTests
{
    public class NoiseGateTests
    {
        [Test] public void BackgroundAndGainNormalize()
        {
            Assert.AreEqual(0, NoiseGate.Normalize(.01f, .02f, .2f));
            Assert.AreEqual(1, NoiseGate.Normalize(.3f, .02f, .2f));
        }
        [Test] public void PeakRejectedSustainedLatchedAndSilenceRearms()
        {
            var gate = new NoiseGate();
            Assert.IsFalse(gate.Step(1, .05f, .001f, .6f, .1f, .2f));
            Assert.IsFalse(gate.Step(0, .1f, .001f, .6f, .1f, .2f));
            Assert.IsTrue(gate.Step(1, .25f, .001f, .6f, .1f, .2f));
            Assert.IsFalse(gate.Step(1, 1, .001f, .6f, .1f, .2f));
            gate.Step(0, .1f, .001f, .6f, .1f, .2f);
            Assert.IsTrue(gate.Step(1, .25f, .001f, .6f, .1f, .2f));
        }
    }
}
