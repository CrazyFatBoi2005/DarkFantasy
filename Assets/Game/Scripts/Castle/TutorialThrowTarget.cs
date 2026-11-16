using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Server-owned throw target (a trigger collider). The stone is a networked item whose flight is simulated by the server's
    /// physics after the server accepted the throw, so the hit is a real physics event on the server: the armed stone
    /// (<c>ThrownStone.Armed</c>) enters this volume. No client reports anything. The obstacle then checks who threw it.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TutorialThrowTarget : MonoBehaviour
    {
        [SerializeField] private PickupThrowObstacle obstacle;

        private void Reset() { var c = GetComponent<Collider>(); if (c != null) c.isTrigger = true; }

        private void OnTriggerEnter(Collider other)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || !manager.IsServer || obstacle == null) return;
            var tracker = other.GetComponentInParent<TutorialStoneTracker>();
            if (tracker == null || !tracker.Stone.Armed) return;
            obstacle.ServerStoneHit(tracker);
        }
    }
}
