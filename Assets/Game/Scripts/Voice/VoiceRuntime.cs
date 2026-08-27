using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Voice
{
    /// <summary>
    /// Brings voice chat up for the whole session without any scene having to hold a VoiceChat
    /// object. Bootstraps beside the lobby, then connects Vivox the moment a network session
    /// starts and tears it down when the session ends.
    ///
    /// Connecting on session start rather than on Play is deliberate: solo Play in the movement
    /// testbed is the most common thing anybody does in this project, and having every one of those
    /// presses sign in to UGS and join a channel costs seconds and fills the console for no reason.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VoiceRuntime : MonoBehaviour
    {
        public static VoiceRuntime Instance { get; private set; }

        VivoxVoiceService service;
        NetworkManager manager;
        bool wasListening;

        public VivoxVoiceService Service => service;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Fast play mode keeps statics alive between sessions — see AGENTS.md.
            if (Instance != null) return;

            var go = new GameObject(nameof(VoiceRuntime));
            DontDestroyOnLoad(go);
            go.AddComponent<VoiceRuntime>();
            go.AddComponent<VoiceSettingsHud>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (manager == null)
            {
                manager = NetworkManager.Singleton;
                if (manager == null) return;
            }

            bool listening = manager.IsListening;
            if (listening == wasListening) return;
            wasListening = listening;

            if (listening) Connect();
            else Disconnect();
        }

        void Connect()
        {
            if (service != null) return;

            // connectOnStart stays off: this object decides when, not the component's own Start.
            var go = new GameObject("Vivox");
            go.transform.SetParent(transform, false);
            service = go.AddComponent<VivoxVoiceService>();
            service.ConnectNow();
        }

        void Disconnect()
        {
            if (service == null) return;
            Destroy(service.gameObject);
            service = null;
        }
    }
}
