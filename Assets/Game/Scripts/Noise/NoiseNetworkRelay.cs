using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Noise
{
    public sealed class NoiseRequestGuard
    {
        uint lastSequence;
        double lastTime = double.NegativeInfinity;
        public bool Accept(uint sequence, float intensity, double now, double interval)
        {
            if (sequence <= lastSequence || float.IsNaN(intensity) || float.IsInfinity(intensity) || intensity < 0 || intensity > 1 || now - lastTime < interval) return false;
            lastSequence = sequence; lastTime = now; return true;
        }
    }

    [RequireComponent(typeof(NoiseChannel))]
    public sealed class NoiseNetworkRelay : MonoBehaviour
    {
        const string Message = "DarkFantasy.Noise.v1";
        [SerializeField, Min(.05f)] float minimumInterval = .25f;
        public event Action<NoiseEvent> ServerNoiseRaised;
        public bool ShowDiagnostics { get; set; } = true;
        public int AcceptedCount { get; private set; }
        public int RejectedCount { get; private set; }
        readonly Dictionary<ulong, NoiseRequestGuard> guards = new Dictionary<ulong, NoiseRequestGuard>();
        NetworkManager manager;
        NoiseChannel channel;
        uint sequence;
        bool registered;
        void OnEnable() { channel = GetComponent<NoiseChannel>(); channel.Submitted += Send; }
        void Update() => EnsureRegistered();
        void EnsureRegistered()
        {
            var current = NetworkManager.Singleton;
            if (manager != current || (registered && !manager.IsListening)) Detach();
            if (registered || current == null || !current.IsListening) return;
            manager = current;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Message, Receive);
            manager.OnClientDisconnectCallback += Disconnected;
            registered = true;
        }
        void Disconnected(ulong id) => guards.Remove(id);
        void OnDisable() { channel.Submitted -= Send; Detach(); }
        void Detach()
        {
            if (manager != null && registered)
            {
                manager.CustomMessagingManager?.UnregisterNamedMessageHandler(Message);
                manager.OnClientDisconnectCallback -= Disconnected;
            }
            registered = false; manager = null; guards.Clear();
        }
        void Send(NoiseEvent noise)
        {
            // Sources can emit during startup before this component gets its first Update.
            EnsureRegistered();
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            { channel.Confirm(noise); return; }
            // World sounds originate in server simulation; clients cannot invent item or creature events.
            if (noise.Kind != NoiseKind.Microphone)
            {
                if (registered && manager.IsServer)
                    Confirm(new NoiseEvent(noise.Source, noise.Position, manager.ServerTime.Time, noise.Intensity, noise.Kind));
                else RejectedCount++;
                return;
            }
            if (!registered || !manager.IsClient || !manager.IsConnectedClient) return;
            using (var writer = new FastBufferWriter(sizeof(uint) + sizeof(float), Allocator.Temp))
            {
                writer.WriteValueSafe(++sequence); writer.WriteValueSafe(noise.Intensity);
                manager.CustomMessagingManager.SendNamedMessage(Message, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }
        void Receive(ulong sender, FastBufferReader reader)
        {
            if (!manager.IsServer) return;
            if (reader.Length != sizeof(uint) + sizeof(float) || !reader.TryBeginRead(sizeof(uint) + sizeof(float))) { RejectedCount++; return; }
            reader.ReadValueSafe(out uint id); reader.ReadValueSafe(out float intensity);
            if (!manager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null) { RejectedCount++; return; }
            if (!guards.TryGetValue(sender, out var guard)) guards[sender] = guard = new NoiseRequestGuard();
            double now = manager.ServerTime.Time;
            if (!guard.Accept(id, intensity, now, minimumInterval)) { RejectedCount++; return; }
            Confirm(new NoiseEvent($"player:{sender}", client.PlayerObject.transform.position, now, intensity, NoiseKind.Microphone));
        }
        void Confirm(NoiseEvent noise)
        {
            if (!channel.Confirm(noise)) { RejectedCount++; return; }
            AcceptedCount++;
            ServerNoiseRaised?.Invoke(noise);
        }
        void OnGUI()
        {
            if (!ShowDiagnostics) return;
            GUI.Label(new Rect(440, 40, 500, 40), $"Network noise: accepted {AcceptedCount}, rejected {RejectedCount}");
        }
    }
}
