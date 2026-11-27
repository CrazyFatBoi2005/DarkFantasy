using System;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.EventFocus
{
    public sealed class EventFocusSource : MonoBehaviour
    {
        [Header("Event")]
        [SerializeField] private Transform lookTarget;
        [SerializeField] private FocusAudience audience;
        [SerializeField, Min(0f)] private float radius = 15f;
        [SerializeField, Min(1f)] private float degreesPerSecond = 540f;
        [Tooltip("Safety release in seconds on the event's clock. Call Complete when the event actually finishes.")]
        [SerializeField, Min(.1f)] private float safetyTimeout = 8f;
        private string activeId;
        private double expires;
        private bool simulationClock;
        private NetworkObject networkTarget;
        private bool tracksNetworkTarget;
        public event Action<string> Ended;
        public string ActiveEventId => activeId;
        internal Transform Target => lookTarget;

        public void Configure(Transform target, FocusAudience recipients)
        {
            lookTarget = target;
            audience = recipients;
        }

        public string Begin(ulong initiator = 0) => Begin(initiator, useSimulationClock: false);

        public string Begin(ulong initiator, bool useSimulationClock, bool playCue = true)
        {
            if (!isActiveAndEnabled) return null;
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening && !manager.IsServer) return null;
            if (lookTarget == null || !lookTarget.gameObject.activeInHierarchy) return null;
            if (!float.IsFinite(safetyTimeout) || safetyTimeout <= 0f || !float.IsFinite(degreesPerSecond) || degreesPerSecond <= 0f) return null;
            Complete();
            simulationClock = useSimulationClock;
            expires = EventFocusPlayer.Clock(simulationClock) + safetyTimeout;
            networkTarget = null; tracksNetworkTarget = false;
            activeId = Guid.NewGuid().ToString("N");
            if (manager != null && manager.IsListening)
            {
                networkTarget = lookTarget.GetComponent<NetworkObject>();
                // A network target must be independently spawned, otherwise there is no stable identity.
                if (networkTarget == null || !networkTarget.IsSpawned) { activeId = null; return null; }
                tracksNetworkTarget = true;
                foreach (var player in NetPlayer.All)
                    if (player != null && player.IsSpawned && EventFocusPlayer.Includes(audience,
                        player.OwnerClientId, initiator, player.transform.position, transform.position, radius))
                        player.BeginEventFocus(activeId, networkTarget, degreesPerSecond, safetyTimeout, simulationClock, playCue);
            }
            else
            {
                foreach (var player in FindObjectsByType<EventFocusPlayer>(FindObjectsSortMode.None))
                    if (EventFocusPlayer.Includes(audience, 0, initiator, player.transform.position, transform.position, radius))
                        player.Begin(activeId, lookTarget, lookTarget.position, degreesPerSecond, safetyTimeout, simulationClock, playCue);
            }
            return activeId;
        }
        public void Complete()
        {
            if (activeId == null) return;
            string endingId = activeId;
            activeId = null;
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening && manager.IsServer)
            {
                foreach (var player in NetPlayer.All)
                    if (player != null && player.IsSpawned) player.CompleteEventFocus(endingId);
            }
            else
            {
                foreach (var player in FindObjectsByType<EventFocusPlayer>(FindObjectsSortMode.None))
                    player.Complete(endingId);
            }
            Ended?.Invoke(endingId);
        }
        private void Update()
        {
            if (activeId != null && (lookTarget == null || !lookTarget.gameObject.activeInHierarchy
                || (tracksNetworkTarget && (networkTarget == null || !networkTarget.IsSpawned))
                || EventFocusPlayer.Clock(simulationClock) >= expires)) Complete();
        }
        private void OnDisable() { Complete(); }
    }
}
