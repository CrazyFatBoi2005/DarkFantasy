using System;
using UHPA.Transitions;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Playground
{
    public readonly struct LabBodyViewState
    {
        public Vector3 GroundPosition
        {
            get;
        }
        public Quaternion LookRotation
        {
            get;
        }
        public TransitionMode Mode
        {
            get;
        }
        public float BodyHeight
        {
            get;
        }
        public float ForwardOffset
        {
            get;
        }
        public LabBodyViewState(Vector3 ground, Quaternion look, TransitionMode mode, float height, float forwardOffset = 0)
        {
            GroundPosition = ground;
            LookRotation = look;
            Mode = mode;
            BodyHeight = height;
            ForwardOffset = forwardOffset;
        }
    }
    public sealed class LabStableViewAnchor : MonoBehaviour
    {
        [SerializeField, Min(.001f), Tooltip("Exponential smoothing time constant, seconds.")] private float smoothingSeconds = .12f;
        [SerializeField, Tooltip("Maximum translation speed in body heights per second.")] private float maxSpeedFraction = 1.2f;
        [SerializeField, Range(0, 1)] private float standingHeight = .88f;
        [SerializeField, Range(0, 1)] private float lowHeight = .36f;
        [SerializeField, Tooltip("Optional secondary sway in body heights; zero means a stable view.")] private float swayAmplitude;
        private bool initialized; private Pose current; private float clock;
        public Pose Evaluate(in LabBodyViewState state, float dt)
        {
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt) || state.BodyHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(dt));
            bool low = state.Mode != TransitionMode.Normal;
            clock += dt;
            var forward = Vector3.ProjectOnPlane(state.LookRotation * Vector3.forward, Vector3.up).normalized;
            var target = state.GroundPosition + forward * state.ForwardOffset + Vector3.up * state.BodyHeight * ((low ? lowHeight : standingHeight) + swayAmplitude * Mathf.Sin(clock));
            if (!initialized)
            {
                current = new Pose(target, state.LookRotation);
                initialized = true;
                return current;
            }
            float weight = 1 - Mathf.Exp(-dt / smoothingSeconds);
            var smoothed = Vector3.Lerp(current.position, target, weight);
            current.position = Vector3.MoveTowards(current.position, smoothed, state.BodyHeight * maxSpeedFraction * dt);
            current.rotation = Quaternion.Slerp(current.rotation, state.LookRotation, weight);
            return current;
        }
        /// <summary>Carry the independent view frame with a validated support; subsequent Evaluate smooths only the character's own motion.</summary>
        public void ApplyTransport(in SupportTransport transport)
        {
            if(!initialized||!transport.HasData)return;
            current=transport.Apply(current);
        }
        public void ResetAnchor()
        {
            initialized = false;
            clock = 0;
        }
    }
}
