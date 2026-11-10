using NUnit.Framework;
using UnityEngine;
using DarkFantasy.Noise;
namespace DarkFantasy.EditorTests
{
    public class NoiseCalibrationTests
    {
        [Test] public void CalibrationRejectsInsufficientDataAndIgnoresIsolatedPeak()
        {
            var calibration = new NoiseCalibration();
            Assert.IsFalse(calibration.TryFinish(out _));
            for (int i = 0; i < 99; i++) calibration.Add(.01f);
            calibration.Add(1);
            Assert.IsTrue(calibration.TryFinish(out var floor));
            Assert.AreEqual(.0135f, floor, .0001f);
        }
        [Test] public void NetworkRejectsReplayFloodAndInvalidIntensity()
        {
            var guard = new NoiseRequestGuard();
            Assert.IsTrue(guard.Accept(1, .8f, 0, .25));
            Assert.IsFalse(guard.Accept(1, .8f, 1, .25));
            Assert.IsFalse(guard.Accept(2, .8f, .1, .25));
            Assert.IsFalse(guard.Accept(2, float.NaN, 1, .25));
            Assert.IsFalse(guard.Accept(2, 1.1f, 1, .25));
            Assert.IsTrue(guard.Accept(2, .8f, 1, .25));
        }
        [Test] public void CalibrationSuppressesEventsThenLoudInputTriggers()
        {
            var go = new GameObject("test");
            try
            {
                var lab = go.AddComponent<NoiseLab>();
                lab.BeginCalibration();
                for (int i = 0; i < 160; i++) lab.ProcessRms(.01f, .02f);
                Assert.IsFalse(lab.IsCalibrating);
                Assert.AreEqual(0, lab.EventCount);
                for (int i = 0; i < 50; i++) lab.ProcessRms(.3f, .02f);
                Assert.AreEqual(1, lab.EventCount);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
