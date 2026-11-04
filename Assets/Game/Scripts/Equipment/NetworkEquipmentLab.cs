using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    public sealed class NetworkEquipmentLab : MonoBehaviour
    {
        [SerializeField] private Camera previewCamera;
        private string address = "127.0.0.1";
        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (previewCamera != null) previewCamera.gameObject.SetActive(manager == null || !manager.IsConnectedClient);
        }
        private void OnGUI()
        {
            var manager = NetworkManager.Singleton; if (manager == null) return;
            GUILayout.BeginArea(new Rect(Screen.width-350,20,330,190), GUI.skin.box);
            GUILayout.Label("Сетевая мастерская");
            if (!manager.IsListening)
            {
                address = GUILayout.TextField(address);
                if (GUILayout.Button("Хост"))
                { manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7791, "0.0.0.0"); manager.StartHost(); }
                if (GUILayout.Button("Подключиться"))
                { manager.GetComponent<UnityTransport>().SetConnectionData(address, 7791); manager.StartClient(); }
            }
            else
            {
                GUILayout.Label("TAB — класс/экипировка; F — предмет/проверка");
                if (GUILayout.Button("Отключиться")) manager.Shutdown();
            }
            GUILayout.EndArea();
        }
    }
}
