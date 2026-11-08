using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
namespace DarkFantasy.Noise
{
    public sealed class NoiseLabNetworkControls : MonoBehaviour
    {
        [SerializeField] string address = "127.0.0.1";
        [SerializeField] ushort port = 7789;
        void Start()
        {
            // Laboratory networking must not join the development voice channel or drive the game lobby.
            if (DarkFantasy.Voice.VoiceRuntime.Instance != null)
                DarkFantasy.Voice.VoiceRuntime.Instance.gameObject.SetActive(false);
            var lobby = FindFirstObjectByType<DarkFantasy.Net.LobbyState>();
            if (lobby != null) lobby.gameObject.SetActive(false);
        }
        void OnGUI()
        {
            var manager = GetComponent<NetworkManager>();
            GUILayout.BeginArea(new Rect(440, 90, 320, 190), GUI.skin.box);
            GUILayout.Label("Noise lab network");
            if (!manager.IsListening)
            {
                address = GUILayout.TextField(address);
                var transport = GetComponent<UnityTransport>();
                if (GUILayout.Button("Start host")) { transport.SetConnectionData("127.0.0.1", port, "0.0.0.0"); manager.StartHost(); }
                if (GUILayout.Button("Connect client")) { transport.SetConnectionData(address, port); manager.StartClient(); }
            }
            else
            {
                GUILayout.Label(manager.IsHost ? "Host" : "Client");
                if (GUILayout.Button("Disconnect")) manager.Shutdown();
            }
            GUILayout.EndArea();
        }
    }
}
