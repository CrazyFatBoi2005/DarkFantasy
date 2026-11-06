using System;
using System.Collections.Generic;
using UHPA.Anatomy;
using UHPA.Diagnostics;
namespace UHPA.Editor.Calibration
{
    [Serializable]
    public sealed class RigProbeSettings
    {
        public int AttemptBudget = 12;
        public bool CancelRequested;
        public float RelativeOffset = .025f;
        public RigQualityLimits Limits;
    }
    [Serializable]
    public sealed class RigProbeMeasurement
    {
        public BoneRole Limb; public float SegmentRelativeError, ContactRelativeError; public bool Unreachable;
    }
    [Serializable]
    public sealed class RigProbeReport
    {
        public string Fingerprint, ProfileDigest, Status, QualityDigest; public int ProfileRevision, QualityVersion, Attempts;
        public bool Passed, Cancelled;
        public float MaxSegmentRelativeError, MaxContactRelativeError;
        public List<RigProbeMeasurement> Measurements = new List<RigProbeMeasurement>();
        public List<string> Diagnostics = new List<string>();
    }
}
