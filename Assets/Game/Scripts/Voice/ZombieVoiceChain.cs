using UnityEngine;

namespace DarkFantasy.Voice
{
    /// Одна точка сборки зомби-цепочки — используют и Vivox-тапы, и мик-тест.
    /// Порядок компонентов = порядок обработки звука.
    public static class ZombieVoiceChain
    {
        public static AudioSource Apply(GameObject target)
        {
            var source = target.GetComponent<AudioSource>();
            if (source == null) source = target.AddComponent<AudioSource>();

            if (target.GetComponent<ZombieVoiceFilter>() == null) // идемпотентно
            {
                target.AddComponent<ZombieVoiceFilter>();

                var lowPass = target.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = 3500f;

                var distortion = target.AddComponent<AudioDistortionFilter>();
                distortion.distortionLevel = 0.3f;

                var chorus = target.AddComponent<AudioChorusFilter>();
                chorus.depth = 0.6f;
                chorus.rate = 1.5f;

                var reverb = target.AddComponent<AudioReverbFilter>();
                reverb.reverbPreset = AudioReverbPreset.StoneCorridor;
            }
            return source;
        }
    }
}
