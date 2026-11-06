using System;
using UnityEngine;
namespace UHPA.Playground
{
    public readonly struct LabMotionCommand : IEquatable<LabMotionCommand>
    {
        public Vector3 DesiredVelocity
        {
            get;
        }
        public float YawRate
        {
            get;
        }
        public LabMotionCommand(Vector3 velocity, float yawRate)
        {
            DesiredVelocity = velocity;
            YawRate = yawRate;
        }
        public bool Equals(LabMotionCommand other) => DesiredVelocity == other.DesiredVelocity && YawRate == other.YawRate;
        public override bool Equals(object other) => other is LabMotionCommand value && Equals(value);
        public override int GetHashCode() => DesiredVelocity.GetHashCode() ^ YawRate.GetHashCode();
    }
    [CreateAssetMenu(menuName = "UHPA/Lab Scenario")]
    public sealed class LabScenarioDefinition : ScriptableObject
    {
        [Header("Repeatable command")]
        [SerializeField, Min(.01f)] private float duration = 4;
        [SerializeField] private Vector3 velocity = Vector3.forward;
        [SerializeField] private float yawRate;
        [SerializeField] private bool restoreActor = true;
        public float Duration => duration;
        public bool RestoreActor => restoreActor;
        public void Configure(float seconds, Vector3 desiredVelocity, float degreesPerSecond, bool restore)
        {
            if (seconds <= 0 || float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            duration = seconds;
            velocity = desiredVelocity;
            yawRate = degreesPerSecond;
            restoreActor = restore;
        }
        public LabMotionCommand CommandAt(float seconds) => seconds >= 0 && seconds < duration ? new LabMotionCommand(velocity, yawRate) : new LabMotionCommand(Vector3.zero, 0);
    }
}
