using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Voice
{
    [DisallowMultipleComponent]
    public sealed class VoiceRuntime : MonoBehaviour
    {
        public static VoiceRuntime Instance { get; private set; }
        public VivoxVoiceService Service { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;

            var go = new GameObject(nameof(VoiceRuntime));
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<VoiceRuntime>();
            Instance.Service = go.AddComponent<VivoxVoiceService>();
            go.AddComponent<VoiceSettingsHud>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            var player = NetPlayer.Local;
            var room = player != null ? player.VoiceRoom : null;
            var camera = Camera.main;
            var body = player != null ? player.transform : null;
            Service.Follow(string.IsNullOrEmpty(room) ? null : "darkfantasy-" + room,
                body, camera != null ? camera.transform : body);
        }
    }
}
