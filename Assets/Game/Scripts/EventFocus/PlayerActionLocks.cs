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
            // A disabled hierarchy must not make an acquired lease disappear from public action guards.
            var locks = player.GetComponentInParent<PlayerActionLocks>(true);
            return locks != null && locks.IsBlocked;
        }
        public IDisposable Acquire()
        {
            var owner = new object();
            owners.Add(owner);
            return new Lease(this, owner);
        }
        internal bool IsOnlyLease(IDisposable lease) =>
            lease is Lease current && owners.Count == 1 && current.IsHeldBy(this);

        private sealed class Lease : IDisposable
        {
            private PlayerActionLocks gate;
            private readonly object owner;
            public Lease(PlayerActionLocks gate, object owner) { this.gate = gate; this.owner = owner; }
            public bool IsHeldBy(PlayerActionLocks source) => gate == source && source.owners.Contains(owner);
            public void Dispose()
            {
                if (gate != null) gate.owners.Remove(owner);
                gate = null;
            }
        }
    }
}
