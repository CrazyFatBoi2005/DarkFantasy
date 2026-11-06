using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Body;
using UHPA.Transitions;
using UnityEngine;
namespace UHPA.Playground
{
    public sealed class LabHandInventory : MonoBehaviour
    {
        private readonly Dictionary<LabHeldItem, HandMask> items = new Dictionary<LabHeldItem, HandMask>();
        private readonly Dictionary<ulong, HandReleaseAck> completed = new Dictionary<ulong, HandReleaseAck>();
        private uint latestRevision;
        public bool ChargingThrow
        {
            get; private set;
        }
        public float ThrowCharge
        {
            get; private set;
        }
        public Vector3 InheritedVelocity
        {
            get; set;
        }
        public Vector3 InheritedAngularVelocity
        {
            get; set;
        }
        public string LastFailure
        {
            get; private set;
        }
        public HandMask OccupiedHands => items.Values.Aggregate(HandMask.None, (a, b) => a | b);
        public void Hold(LabHeldItem item, HandMask hands)
        {
            if (item == null || hands == HandMask.None || (hands & ~HandMask.Both) != 0)
                throw new ArgumentException("Item and valid hands required.");
            if ((OccupiedHands & hands) != 0)
                throw new InvalidOperationException("A hand is already occupied.");
            items.Add(item, hands);
            item.Attach();
        }
        public void BeginChargedThrow(float charge)
        {
            ChargingThrow = true;
            ThrowCharge = Mathf.Max(0, charge);
        }
        public void CancelIncompatibleAction()
        {
            ChargingThrow = false;
            ThrowCharge = 0;
        }
        public HandReleaseAck ReleaseRequiredHands(HandReleaseRequest request)
        {
            if (completed.TryGetValue(request.ActionId, out var previous))
                return previous;
            if (request.BodyRevision < latestRevision)
                return new HandReleaseAck(request.ActionId, request.BodyRevision, HandMask.None, false);
            latestRevision = request.BodyRevision;
            HandMask released = HandMask.None;
            LastFailure = null;
            // A two-handed prop is one item; releasing either requested hand drops it once and frees both.
            foreach (var pair in items.ToArray())
            {
                if ((pair.Value & request.Hands) == 0)
                    continue;
                if (pair.Key == null)
                {
                    LastFailure = "Held item disappeared before a confirmed release.";
                    continue;
                }
                if (!pair.Key.Drop(InheritedVelocity, InheritedAngularVelocity))
                {
                    LastFailure = "Item refused release; occupancy retained.";
                    continue;
                }
                released |= pair.Value;
                items.Remove(pair.Key);
            }
            bool success = (released & request.Hands) == request.Hands;
            if (!success && string.IsNullOrEmpty(LastFailure))
                LastFailure = "No matching held item confirmed all requested hands as released.";
            var ack = new HandReleaseAck(request.ActionId, request.BodyRevision, released, success);
            completed[request.ActionId] = ack;
            return ack;
        }
    }
}
