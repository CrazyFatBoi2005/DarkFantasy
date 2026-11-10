using DarkFantasy.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Map
{
    public sealed class MapLabControls : MonoBehaviour
    {
        [SerializeField] private GameObject offlinePlayer;
        [SerializeField] private MapSession session;
        private Behaviour voice;
        private Behaviour voiceHud;
        private bool voiceWasEnabled, hudWasEnabled;
        private void Start()
        {
            voice = DarkFantasy.Voice.VoiceRuntime.Instance;
            if (voice == null) return;
            voiceWasEnabled = voice.enabled; voice.enabled = false;
            voiceHud = voice.GetComponent<DarkFantasy.Voice.VoiceSettingsHud>();
            if (voiceHud != null) { hudWasEnabled = voiceHud.enabled; voiceHud.enabled = false; }
        }
        private void OnDestroy()
        {
            if (voice) voice.enabled = voiceWasEnabled;
            if (voiceHud) voiceHud.enabled = hudWasEnabled;
        }
        private string address = "127.0.0.1";
        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null) return;
            offlinePlayer.SetActive(!manager.IsListening);
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (!manager.IsListening && keyboard.f6Key.wasPressedThisFrame) StartHost();
            if (!manager.IsListening && keyboard.f7Key.wasPressedThisFrame) StartClient();
            Transform player = session.LocalPlayer;
            if (player == null) return;
            if (keyboard.f8Key.wasPressedThisFrame)
            {
                var map = player.GetComponent<PlayerMapView>(); map?.NotifyDamage();
            }
            if (keyboard.f9Key.wasPressedThisFrame)
            {
                var controller = player.GetComponent<CharacterController>();
                bool wasEnabled = controller != null && controller.enabled;
                if (wasEnabled) controller.enabled = false;
                Vector3 position = player.position; position.y = position.y < 4 ? 6 : 1;
                player.position = position;
                if (wasEnabled) controller.enabled = true;
            }
        }
        private void StartHost()
        {
            session.SaveNow();
            var manager = NetworkManager.Singleton;
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7796, "0.0.0.0");
            manager.StartHost();
        }
        private void StartClient()
        {
            session.SaveNow();
            var manager = NetworkManager.Singleton;
            manager.GetComponent<UnityTransport>().SetConnectionData(address, 7796);
            manager.StartClient();
        }
        private void OnGUI()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null) return;
            if (session.LocalPlayer && session.LocalPlayer.GetComponent<PlayerMapView>() is PlayerMapView map && map.IsOpen) return;
            GUI.Label(new Rect(15, Screen.height - 85, 950, 25), "Map Lab: WASD / M map / F6 host / F7 join / F8 damage / F9 floor");
            if (!manager.IsListening && Cursor.lockState != CursorLockMode.Locked)
            {
                address = GUI.TextField(new Rect(15, Screen.height - 55, 160, 24), address);
                if (GUI.Button(new Rect(180, Screen.height - 55, 85, 24), "Host")) StartHost();
                if (GUI.Button(new Rect(270, Screen.height - 55, 85, 24), "Join")) StartClient();
            }
        }
    }
}
