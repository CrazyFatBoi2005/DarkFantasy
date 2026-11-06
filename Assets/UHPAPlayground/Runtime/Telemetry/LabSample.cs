using System;
using UnityEngine;
namespace UHPA.Playground
{
    [Serializable]
    public struct LabSample
    {
        [SerializeField] private float time;
        [SerializeField] private Vector3 position, velocity, acceleration;
        [SerializeField] private bool grounded;
        [SerializeField] private string surfaceId, owner;
        public float Time => time;
        public Vector3 Position => position;
        public LabSample(float seconds, in LabMotionSample motion, string bodyOwner)
        {
            time = seconds;
            position = motion.Position;
            velocity = motion.Velocity;
            acceleration = motion.Acceleration;
            grounded = motion.Grounded;
            surfaceId = motion.Surface != null ? motion.Surface.Id : "none";
            owner = bodyOwner;
        }
    }
}
