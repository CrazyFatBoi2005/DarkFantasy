using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    public sealed class EquipmentSessionStore : MonoBehaviour
    {
        private readonly Dictionary<ulong, EquipmentSnapshot> saved = new Dictionary<ulong, EquipmentSnapshot>();
        private NetworkManager manager;
        public static EquipmentSessionStore For(NetworkManager manager)
        {
            var store = manager.GetComponent<EquipmentSessionStore>();
            if (store == null) store = manager.gameObject.AddComponent<EquipmentSessionStore>();
            return store;
        }
        private void Awake()
        {
            manager = GetComponent<NetworkManager>();
            manager.OnClientDisconnectCallback += Remove;
            manager.OnServerStopped += Clear;
        }
        public bool TryGet(ulong owner, out EquipmentSnapshot snapshot) => saved.TryGetValue(owner, out snapshot);
        public void Save(ulong owner, EquipmentSnapshot snapshot) { if (manager.IsServer) saved[owner] = snapshot; }
        private void Remove(ulong owner) => saved.Remove(owner);
        private void Clear(bool _) => saved.Clear();
        private void OnDestroy()
        {
            if (manager == null) return;
            manager.OnClientDisconnectCallback -= Remove; manager.OnServerStopped -= Clear;
            saved.Clear();
        }
    }
}
