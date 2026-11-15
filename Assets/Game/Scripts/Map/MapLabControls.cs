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
        [Header("Presentation preview")]
        [SerializeField] private Vector3 previewOffset = new Vector3(1.8f, 1.8f, -2.2f);
        [SerializeField] private Vector3 previewFocus = new Vector3(0, 1.15f, .45f);
        private Behaviour voice;
        private Camera preview, eye;
        private PlayerMapView previewMap;
        private Behaviour voiceHud;
        private bool voiceWasEnabled, hudWasEnabled;
        private void Start()
        {
            AddSample("Guide", MapMarker.Kind.Npc, new Vector3(-3,1,3));
            AddSample("Lever", MapMarker.Kind.Interaction, new Vector3(4,1,3));
            AddSample("Chest", MapMarker.Kind.Interaction, new Vector3(4,6,3));
            voice = DarkFantasy.Voice.VoiceRuntime.Instance;
            if (voice == null) return;
            voiceWasEnabled = voice.enabled; voice.enabled = false;
            voiceHud = voice.GetComponent<DarkFantasy.Voice.VoiceSettingsHud>();
            if (voiceHud != null) { hudWasEnabled = voiceHud.enabled; voiceHud.enabled = false; }
        }
        private void AddSample(string label, MapMarker.Kind kind, Vector3 point)
        {
            var sample = new GameObject(label);
            sample.transform.SetParent(transform);
            sample.transform.position = point;
            sample.AddComponent<MapMarker>().Configure(kind);
        }
        private void OnDestroy()
        {
            EndPreview();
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
            if (keyboard.gKey.wasPressedThisFrame)
                player.GetComponent<PlayerMapView>()?.TryPingFromView();
            if (keyboard.f10Key.wasPressedThisFrame)
            {
                if (preview) EndPreview();
                else BeginPreview(player);
            }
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
        public void SetReadingPreview(bool enabled)
        {
            if (!enabled) EndPreview();
            else if (!preview && session.LocalPlayer) BeginPreview(session.LocalPlayer);
        }
        private void BeginPreview(Transform player)
        {
            previewMap = player.GetComponent<PlayerMapView>();
            eye = player.GetComponentInChildren<Camera>();
            if (!previewMap || !eye) return;
            preview = new GameObject("Gesture preview camera").AddComponent<Camera>();
            preview.transform.SetParent(transform);
            preview.CopyFrom(eye);
            eye.enabled = false;
            previewMap.SetWorldPingCamera(preview);
            UpdatePreview();
        }

        private void LateUpdate()
        {
            if (!preview) return;
            if (!eye || !previewMap || previewMap.transform != session.LocalPlayer) { EndPreview(); return; }
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            var actor = previewMap.transform;
            Vector3 position = actor.position + actor.right*previewOffset.x + actor.forward*previewOffset.z + Vector3.up*previewOffset.y;
            preview.transform.SetPositionAndRotation(position,Quaternion.LookRotation(
                actor.position + actor.right*previewFocus.x + actor.forward*previewFocus.z + Vector3.up*previewFocus.y - position));
        }

        private void EndPreview()
        {
            if (previewMap) previewMap.SetWorldPingCamera(null);
            if (eye) eye.enabled = true;
            if (preview) Destroy(preview.gameObject);
            preview = null; eye = null; previewMap = null;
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
            GUI.Label(new Rect(15, Screen.height - 85, 950, 25), "Map Lab: WASD / M map / G / MMB ping / F6 host / F7 join / F8 damage / F9 floor / F10 gesture camera");
            if (!manager.IsListening && Cursor.lockState != CursorLockMode.Locked)
            {
                address = GUI.TextField(new Rect(15, Screen.height - 55, 160, 24), address);
                if (GUI.Button(new Rect(180, Screen.height - 55, 85, 24), "Host")) StartHost();
                if (GUI.Button(new Rect(270, Screen.height - 55, 85, 24), "Join")) StartClient();
            }
        }
    }
}
