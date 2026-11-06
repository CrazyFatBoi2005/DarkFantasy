using System.Collections.Generic;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Poses;
using UHPA.Diagnostics;
using UnityEngine;
namespace UHPA.Recovery
{
    public sealed class RecoveryContext
    {
        public Pose GroundPose; public bool SpaceClear, GameAllowed;
        public List<SupportContact> Supports = new List<SupportContact>();
        public float Duration = 1.2f;
        public RigQualityLimits Limits;
        public RigQualitySnapshot? FrozenQuality;
    }
    public sealed class RecoveryPlan
    {
        public BodyState Body
        {
            get;
        }
        public BodyPose InitialPose
        {
            get;
        }
        public BodyPose TargetPose
        {
            get;
        }
        public List<SupportContact> Supports
        {
            get;
        }
        public float Duration
        {
            get;
        }
        public float CapsuleHeight
        {
            get;
        }
        public float CapsuleRadius
        {
            get;
        }
        public Vector3 CapsuleCenter
        {
            get;
        }
        public float ContactError
        {
            get;
        }
        public RigQualitySnapshot Quality
        {
            get;
        }
        internal RecoveryPlan(BodyState state, BodyPose initial, BodyPose target, List<SupportContact> supports, float duration, float height, float error, RigQualitySnapshot quality)
        {
            Body = state;
            InitialPose = initial;
            TargetPose = target;
            Supports = supports;
            Duration = Mathf.Max(.1f, duration);
            CapsuleHeight = height * .4f;
            CapsuleRadius = height * .18f;
            CapsuleCenter = new Vector3(0, height * .205f, height * .18f);
            ContactError = error;
            Quality = quality;
        }
    }
    public readonly struct RecoveryProgress
    {
        public bool Completed
        {
            get;
        }
        public bool Failed
        {
            get;
        }
        public float Fraction
        {
            get;
        }
        public string Reason
        {
            get;
        }
        public RecoveryProgress(bool complete, bool failed, float fraction, string reason = null)
        {
            Completed = complete;
            Failed = failed;
            Fraction = fraction;
            Reason = reason;
        }
    }
}
