using DarkFantasy.Voice;
using NUnit.Framework;

namespace DarkFantasy.Tests
{
    public class PlayerVoiceFilterTests
    {
        const int SampleRate = 48000;

        static float[] Sine(int samples, float amp = 0.3f)
        {
            var buf = new float[samples];
            for (int i = 0; i < samples; i++)
                buf[i] = amp * (float)System.Math.Sin(2.0 * System.Math.PI * 220.0 * i / SampleRate);
            return buf;
        }

        [Test]
        public void Process_ZeroMixZeroDrive_IsExactBypass()
        {
            var input = Sine(512);
            var data = (float[])input.Clone();

            PlayerVoiceFilter.Process(data, 1, SampleRate, 0.0, 55f, ringMix: 0f, drive: 0f);

            for (int i = 0; i < data.Length; i++)
                Assert.AreEqual(input[i], data[i], 1e-6f, $"sample {i}");
        }

        [Test]
        public void Process_FullRingOnDc_ModulatesAndStaysBounded()
        {
            var data = new float[4096];
            for (int i = 0; i < data.Length; i++) data[i] = 0.5f; // DC вместо голоса

            PlayerVoiceFilter.Process(data, 1, SampleRate, 0.0, 55f, ringMix: 1f, drive: 1f);

            float min = float.MaxValue, max = float.MinValue;
            foreach (var s in data) { if (s < min) min = s; if (s > max) max = s; }

            Assert.Less(min, -0.1f, "кольцевая модуляция должна уводить сигнал в минус");
            Assert.Greater(max, 0.1f, "и в плюс");
            Assert.LessOrEqual(max, 1f, "насыщение держит сигнал в границах");
            Assert.GreaterOrEqual(min, -1f);
        }

        [Test]
        public void Process_ReturnedPhase_ContinuesAcrossBuffers()
        {
            // один длинный буфер == два коротких с переносом фазы
            var whole = Sine(1024);
            var split = (float[])whole.Clone();

            PlayerVoiceFilter.Process(whole, 1, SampleRate, 0.0, 55f, 1f, 0f);

            var firstHalf = new float[512];
            var secondHalf = new float[512];
            System.Array.Copy(split, 0, firstHalf, 0, 512);
            System.Array.Copy(split, 512, secondHalf, 0, 512);
            double phase = PlayerVoiceFilter.Process(firstHalf, 1, SampleRate, 0.0, 55f, 1f, 0f);
            PlayerVoiceFilter.Process(secondHalf, 1, SampleRate, phase, 55f, 1f, 0f);

            for (int i = 0; i < 512; i++)
            {
                Assert.AreEqual(whole[i], firstHalf[i], 1e-5f, $"first half, sample {i}");
                Assert.AreEqual(whole[512 + i], secondHalf[i], 1e-5f, $"second half, sample {i}");
            }
        }
    }
}
