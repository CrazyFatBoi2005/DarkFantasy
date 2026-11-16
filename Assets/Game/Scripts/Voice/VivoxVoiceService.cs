using System;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

namespace DarkFantasy.Voice
{
    [DisallowMultipleComponent]
    public class VivoxVoiceService : MonoBehaviour
    {
        const float PositionInterval = .25f;
        string activeRoom;
        string requestedRoom;
        bool switching;
        bool resetChannels = true;
        float nextPosition;

        public bool IsConnected => activeRoom != null && activeRoom == requestedRoom;
        public string LastError { get; private set; } = "";

        internal void Follow(string room, Transform speaker, Transform ears)
        {
            if (room != requestedRoom)
            {
                requestedRoom = room;
                LastError = "";
            }
            if (!switching && activeRoom != requestedRoom && LastError.Length == 0)
                SwitchRoom();

            if (!IsConnected || speaker == null || ears == null || Time.unscaledTime < nextPosition) return;
            nextPosition = Time.unscaledTime + PositionInterval;
            VivoxService.Instance.Set3DPosition(speaker.position, ears.position, ears.forward, ears.up, activeRoom);
        }

        async void SwitchRoom()
        {
            switching = true;
            var room = requestedRoom;
            try
            {
                if (activeRoom != null)
                {
                    await VivoxService.Instance.LeaveChannelAsync(activeRoom);
                    activeRoom = null;
                }
                if (room == null || !this || room != requestedRoom) return;
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();

                var voice = VivoxService.Instance;
                await voice.InitializeAsync();
                if (!voice.IsLoggedIn) await voice.LoginAsync();
                if (resetChannels)
                {
                    await voice.LeaveAllChannelsAsync();
                    resetChannels = false;
                }
                if (!this || room != requestedRoom) return;

                // Apply the saved mute before joining so reconnects cannot briefly open a muted mic.
                if (PlayerPrefs.GetInt(VoiceSettingsHud.PrefMuted, 0) != 0) voice.MuteInputDevice();
                else voice.UnmuteInputDevice();
                await voice.JoinPositionalChannelAsync(room, ChatCapability.AudioOnly,
                    new Channel3DProperties());
                if (!this)
                {
                    await voice.LeaveChannelAsync(room);
                    return;
                }
                activeRoom = room;
                nextPosition = 0f;
            }
            catch (Exception e)
            {
                if (room == requestedRoom) LastError = e.Message;
                Debug.LogWarning($"[Voice] Could not switch voice room: {e.Message}");
            }
            finally
            {
                switching = false;
            }
        }

        async void OnDestroy()
        {
            requestedRoom = null;
            if (activeRoom == null || switching) return;
            try { await VivoxService.Instance.LeaveChannelAsync(activeRoom); }
            catch (Exception e) { Debug.LogWarning($"[Voice] Could not leave voice room: {e.Message}"); }
        }
    }
}
