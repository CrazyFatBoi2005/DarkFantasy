using System;
using UnityEngine;
namespace UHPA.Transitions
{
    [Serializable]
    public sealed class TransitionPolicy
    {
        [SerializeField, Min(0), Tooltip("Minimum physical fall time before considering recovery.")] private float minimumFallSeconds = .35f;
        public float MinimumFallSeconds => minimumFallSeconds;
    }
    public struct BodyFeedback
    {
        public HandReleaseAck? HandAck;
        public bool PhysicsSettled, RecoveryAllowed, SupportValid, RecoveryCompleted, RecoveryFailed;
        public ulong RecoveryActionId; public uint BodyRevision;
    }
}
