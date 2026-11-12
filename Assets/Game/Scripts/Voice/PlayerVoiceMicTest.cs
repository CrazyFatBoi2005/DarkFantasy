using System.Collections;
using UnityEngine;

namespace DarkFantasy.Voice
{
    /// Локальный тест голосовых эффектов игрока без сети: микрофон → цепочка голосовых эффектов → уши.
    /// Только наушники, иначе заведётся. Крутить параметры фильтров можно прямо
    /// в инспекторе во время Play. Удалить объект из сцены = выключить тест.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Voice", sourceAssembly: "Assembly-CSharp", sourceClassName: "ZombieVoiceMicTest")]
    public class PlayerVoiceMicTest : MonoBehaviour
    {
        const int SampleRate = 48000;

        AudioSource _source;

        IEnumerator Start()
        {
            if (Microphone.devices.Length == 0)
            {
                Debug.LogError("[VoiceTest] Микрофон не найден");
                yield break;
            }

            var clip = Microphone.Start(null, true, 1, SampleRate);
            while (Microphone.GetPosition(null) <= 0) yield return null;

            _source = PlayerVoiceChain.Apply(gameObject);
            _source.clip = clip;
            _source.loop = true;
            _source.Play();
            Debug.Log("[VoiceTest] Говори в микрофон — слышишь обработанный голос. Наушники обязательны.");
        }

        void OnDestroy()
        {
            if (Microphone.IsRecording(null)) Microphone.End(null);
        }
    }
}
