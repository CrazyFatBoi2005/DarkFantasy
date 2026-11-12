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
    /// на каждого удалённого участника — participant tap с цепочкой голосовых эффектов.
    public class VivoxVoiceService : MonoBehaviour, IVoiceService
    {
        // ponytail: один общий канал; имена каналов принесёт лобби, когда появится
        public const string DevChannel = "darkfantasy-dev";

        [SerializeField] bool connectOnStart = true;
        // тест соло: echo-канал, сервер возвращает твой же голос через полный тракт
        [SerializeField] bool echoChannel;

        public bool IsConnected { get; private set; }
        public event Action<string, AudioSource> PlayerVoiceReady;
        public event Action<string> PlayerVoiceLost;

        readonly Dictionary<string, GameObject> _taps = new Dictionary<string, GameObject>();

        /// Последняя ошибка подключения — HUD показывает её вместо молчаливого «нет звука».
        public string LastError { get; private set; } = "";

        void Start()
        {
            if (connectOnStart) Kick();
        }

        /// Явный старт для инстансов, созданных в рантайме (см. VoiceRuntime): решение «когда»
        /// принимает вызывающий, а не Start этого компонента.
        public void ConnectNow()
        {
            connectOnStart = false;
            Kick();
        }

        async void Kick()
        {
            try
            {
                await Connect();
            }
            catch (Exception e)
            {
                LastError = e.Message;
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
            if (echoChannel)
                await VivoxService.Instance.JoinEchoChannelAsync(DevChannel + "-echo", ChatCapability.AudioOnly);
            else
                await VivoxService.Instance.JoinGroupChannelAsync(DevChannel, ChatCapability.AudioOnly);

            IsConnected = true;
            Debug.Log($"[Voice] Connected to Vivox, channel '{DevChannel}'" + (echoChannel ? " (echo)" : ""));
        }

        public void SetSelfMuted(bool muted)
        {
            if (muted) VivoxService.Instance.MuteInputDevice();
            else VivoxService.Instance.UnmuteInputDevice();
        }

        void OnParticipantAdded(VivoxParticipant participant)
        {
            // в echo-канале «собеседник» — это ты сам, tap нужен и на себя
            if ((participant.IsSelf && !echoChannel) || _taps.ContainsKey(participant.PlayerId)) return;

            var tap = participant.CreateVivoxParticipantTap($"VoiceTap_{participant.DisplayName}");
            tap.transform.SetParent(transform, false);
            var source = PlayerVoiceChain.Apply(tap.gameObject);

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
