using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

namespace DarkFantasy.Voice
{
    /// Vivox-реализация IVoiceService: анонимный вход в UGS, общий канал,
    /// на каждого удалённого участника — participant tap с зомби-цепочкой.
    public class VivoxVoiceService : MonoBehaviour, IVoiceService
    {
        // ponytail: один общий канал; имена каналов принесёт лобби, когда появится
        public const string DevChannel = "darkfantasy-dev";

        [SerializeField] bool connectOnStart = true;

        public bool IsConnected { get; private set; }
        public event Action<string, AudioSource> PlayerVoiceReady;
        public event Action<string> PlayerVoiceLost;

        readonly Dictionary<string, GameObject> _taps = new Dictionary<string, GameObject>();

        async void Start()
        {
            if (!connectOnStart) return;
            try
            {
                await Connect();
            }
            catch (Exception e)
            {
                Debug.LogError($"[Voice] Vivox connect failed: {e}");
            }
        }

        public async Task Connect()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            await VivoxService.Instance.InitializeAsync();

            // fast play mode: VivoxService переживает выход из Play — сначала снять, потом подписать
            VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
            VivoxService.Instance.ParticipantAddedToChannel += OnParticipantAdded;
            VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;
            VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantRemoved;

            if (!VivoxService.Instance.IsLoggedIn)
                await VivoxService.Instance.LoginAsync();
            await VivoxService.Instance.JoinGroupChannelAsync(DevChannel, ChatCapability.AudioOnly);

            IsConnected = true;
            Debug.Log($"[Voice] Connected to Vivox, channel '{DevChannel}'");
        }

        public void SetSelfMuted(bool muted)
        {
            if (muted) VivoxService.Instance.MuteInputDevice();
            else VivoxService.Instance.UnmuteInputDevice();
        }

        void OnParticipantAdded(VivoxParticipant participant)
        {
            if (participant.IsSelf || _taps.ContainsKey(participant.PlayerId)) return;

            var tap = participant.CreateVivoxParticipantTap($"VoiceTap_{participant.DisplayName}");
            tap.transform.SetParent(transform, false);
            var source = Zombify(tap.gameObject);

            _taps[participant.PlayerId] = tap.gameObject;
            PlayerVoiceReady?.Invoke(participant.PlayerId, source);
        }

        void OnParticipantRemoved(VivoxParticipant participant)
        {
            if (!_taps.TryGetValue(participant.PlayerId, out var go)) return;
            _taps.Remove(participant.PlayerId);
            if (go != null) Destroy(go);
            PlayerVoiceLost?.Invoke(participant.PlayerId);
        }

        /// Зомби-цепочка на tap: ring mod (свой) → lowpass → distortion → chorus → reverb.
        /// Значения стартовые, тюнить на слух (design/25-voice-chat.md).
        static AudioSource Zombify(GameObject tap)
        {
            tap.AddComponent<ZombieVoiceFilter>();

            var lowPass = tap.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 3500f;

            var distortion = tap.AddComponent<AudioDistortionFilter>();
            distortion.distortionLevel = 0.3f;

            var chorus = tap.AddComponent<AudioChorusFilter>();
            chorus.depth = 0.6f;
            chorus.rate = 1.5f;

            var reverb = tap.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.StoneCorridor;

            return tap.GetComponent<AudioSource>();
        }

        async void OnDestroy()
        {
            _taps.Clear();
            if (!IsConnected) return;
            IsConnected = false;
            try
            {
                VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
                VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;
                if (VivoxService.Instance.IsLoggedIn)
                    await VivoxService.Instance.LogoutAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Voice] Vivox logout failed: {e.Message}");
            }
        }
    }
}
