using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.EventFocus
{
    [DisallowMultipleComponent]
    public sealed class PlayerActionLocks : MonoBehaviour
    {
        private readonly HashSet<object> owners = new HashSet<object>();
        public bool IsBlocked => owners.Count != 0;
        public static bool Blocks(Component player)
        {
            var locks = player.GetComponentInParent<PlayerActionLocks>();
            return locks != null && locks.IsBlocked;
        }
        public IDisposable Acquire()
        {
            var owner = new object();
            owners.Add(owner);
            return new Lease(this, owner);
        }
        private sealed class Lease : IDisposable
        {
            private PlayerActionLocks gate;
            private readonly object owner;
            public Lease(PlayerActionLocks gate, object owner) { this.gate = gate; this.owner = owner; }
            public void Dispose()
            {
                if (gate != null) gate.owners.Remove(owner);
                gate = null;
            }
        }
    }
}
