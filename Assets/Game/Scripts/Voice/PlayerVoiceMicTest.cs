using System.Collections;
using Unity.Netcode;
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
        bool recording;
        static bool InSession => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        IEnumerator Start()
        {
            if (InSession) yield break;
            if (Microphone.devices.Length == 0)
            {
                Debug.LogError("[VoiceTest] Микрофон не найден");
                yield break;
            }

            var clip = Microphone.Start(null, true, 1, SampleRate);
            if (clip == null) yield break;
            recording = true;
            while (recording && Microphone.GetPosition(null) <= 0) yield return null;
            if (!recording) yield break;

            _source = PlayerVoiceChain.Apply(gameObject);
            _source.clip = clip;
            _source.loop = true;
            _source.Play();
            Debug.Log("[VoiceTest] Говори в микрофон — слышишь обработанный голос. Наушники обязательны.");
        }

        void Update()
        {
            if (recording && InSession) Stop();
        }

        void OnDisable() => Stop();

        void Stop()
        {
            if (!recording) return;
            recording = false;
            if (_source != null) _source.Stop();
            Microphone.End(null);
        }
    }
}
