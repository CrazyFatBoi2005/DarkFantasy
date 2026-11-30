using System;
using System.Threading.Tasks;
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
        bool channelPresent;
        internal IVivoxService ChannelService { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        IUnityServices lowerServices;
        IVivoxService lowerVoice;
#endif

        public bool IsConnected => channelPresent && activeRoom != null && activeRoom == requestedRoom;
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
            // Login can survive a lost channel. Do not enqueue Set3DPosition calls for a channel that no longer exists.
            if(!ChannelService.IsLoggedIn || !ChannelService.ActiveChannels.ContainsKey(activeRoom))
            {
                channelPresent=false;activeRoom=null;LastError="Voice channel disconnected";
                return;
            }
            ChannelService.Set3DPosition(speaker.position, ears.position, ears.forward, ears.up, activeRoom);
        }

        async Task<IVivoxService> GetRoomService()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var network = Unity.Netcode.NetworkManager.Singleton;
            if (DarkFantasy.FranksConveyor.FarmSheepPlaytest.OwnsSceneLifecycle(network))
            {
                var transport = network.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>();
                // Authentication's anonymous session cache is shared by every copy of the macOS app.
                // The server assigns different peer IDs within each transport endpoint.
                string profile = $"farm-{transport.ConnectionData.Port}-{network.LocalClientId:x}";
                lowerServices ??= UnityServices.CreateServices();
                if (lowerServices.State != ServicesInitializationState.Initialized)
                    await lowerServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
                var auth = lowerServices.GetAuthenticationService();
                if (auth.Profile != profile)
                {
                    if (auth.IsSignedIn) auth.SignOut();
                    auth.SwitchProfile(profile);
                }
                if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
                lowerVoice = lowerServices.GetVivoxService();
                Debug.Log($"[Voice] Lower conveyor voice profile {profile}.");
                return lowerVoice;
            }
#endif
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            return VivoxService.Instance;
        }

        async void SwitchRoom()
        {
            switching = true;
            var room = requestedRoom;
            try
            {
                if (activeRoom != null)
                {
                    channelPresent=false;
                    await ChannelService.LeaveChannelAsync(activeRoom);
                    activeRoom = null;
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (lowerVoice != null && lowerVoice.IsLoggedIn)
                    await lowerVoice.LogoutAsync();
#endif
                if (room == null || !this || room != requestedRoom) return;
                var voice = await GetRoomService();
                if (!ReferenceEquals(ChannelService, voice)) resetChannels = true;
                ChannelService = voice;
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
                channelPresent=voice.IsLoggedIn && voice.ActiveChannels.ContainsKey(room);
                if(!channelPresent){activeRoom=null;LastError="Voice channel disconnected";}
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
            channelPresent=false;
            if (activeRoom == null || switching) return;
            try { await ChannelService.LeaveChannelAsync(activeRoom); }
            catch (Exception e) { Debug.LogWarning($"[Voice] Could not leave voice room: {e.Message}"); }
        }
    }
}
