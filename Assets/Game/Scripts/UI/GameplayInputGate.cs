using System;
using System.Collections.Generic;
using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.UI
{
    public static class GameplayInputGate
    {
        private sealed class Lease : IDisposable
        {
            public void Dispose() => leases.Remove(this);
        }

        private static readonly HashSet<IDisposable> leases = new HashSet<IDisposable>();
        private static int suppressedFrame = -1;
        public static bool HasLocks => leases.Count != 0;
        public static bool IsBlocked => HasLocks || suppressedFrame == Time.frameCount;

        public static IDisposable Acquire()
        {
            var lease = new Lease();
            leases.Add(lease);
            return lease;
        }

        public static void SuppressCurrentFrame() => suppressedFrame = Time.frameCount;

        public static bool Blocks(Component player)
        {
            if (player == null) return false;
            if (DarkFantasy.EventFocus.PlayerActionLocks.Blocks(player)) return true;
            if (!IsBlocked) return false;
            var network = player.GetComponent<NetPlayer>();
            if (network != null && network.IsSpawned) return network.IsOwner;
            var camera = player.GetComponentInChildren<Camera>();
            return camera != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            leases.Clear();
            suppressedFrame = -1;
        }
    }
}
