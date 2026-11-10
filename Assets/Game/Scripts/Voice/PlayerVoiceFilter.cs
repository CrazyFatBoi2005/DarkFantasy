using UnityEngine;

namespace DarkFantasy.Voice
{
    /// Кольцевая модуляция + мягкое насыщение — то, чего нет в штатных фильтрах Unity.
    /// Остальная цепочка голосовых эффектов (lowpass, distortion, chorus, reverb) вешается рядом
    /// штатными компонентами, порядок компонентов = порядок обработки.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Voice", sourceAssembly: "Assembly-CSharp", sourceClassName: "ZombieVoiceFilter")]
    public class PlayerVoiceFilter : MonoBehaviour
    {
        [Range(0f, 1f)] public float ringMix = 0.55f; // доля кольцевой модуляции
        [Range(20f, 200f)] public float ringHz = 55f; // несущая «голоса монстра», классика 40–80 Гц
        [Range(0f, 1f)] public float drive = 0.35f;   // насыщение/хрип

        double _phase;
        int _sampleRate;

        void Awake()
        {
            _sampleRate = AudioSettings.outputSampleRate;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            _phase = Process(data, channels, _sampleRate, _phase, ringHz, ringMix, drive);
        }

        /// Чистая DSP-функция (без состояния компонента), покрыта EditMode-тестом.
        /// Возвращает фазу несущей для следующего буфера.
        public static double Process(float[] data, int channels, int sampleRate,
                                     double phase, float ringHz, float ringMix, float drive)
        {
            double inc = 2.0 * System.Math.PI * ringHz / sampleRate;
            for (int i = 0; i < data.Length; i += channels)
            {
                float mod = (float)System.Math.Sin(phase);
                phase += inc;
                for (int c = 0; c < channels && i + c < data.Length; c++)
                {
                    float s = data[i + c];
                    float ringed = Mathf.Lerp(s, s * mod, ringMix);
                    // drive=0 — точный байпас, drive=1 — жёсткое насыщение
                    float clipped = (float)System.Math.Tanh(ringed * 4f);
                    data[i + c] = Mathf.Lerp(ringed, clipped, drive);
                }
            }
            return phase % (2.0 * System.Math.PI);
        }
    }
}
