using System;
using UHPA.Anatomy;
using UHPA.Editor.Calibration;
using UHPA.Diagnostics;
using UnityEngine;
namespace UHPA.Editor.Profiles
{
    public sealed class RigProfileTransaction : IDisposable
    {
        private bool disposed; private RigProbeReport validated;
        private RigQualityLimits validatedLimits;
        private bool explicitLimits;
        public RigDefinition Accepted
        {
            get;
        }
        public RigDefinition Candidate
        {
            get;
        }
        public string ReviewNote
        {
            get; private set;
        }
        internal RigProfileTransaction(RigDefinition accepted)
        {
            Accepted = accepted;
            Candidate = UnityEngine.Object.Instantiate(accepted);
            Candidate.name = accepted.name + " Candidate";
        }
        public RigValidationReport Validate(RigProbeReport report, RigQualityLimits limits = null)
        {
            EnsureOpen();
            var validation = new RigValidationReport();
            if (report == null || !report.Passed || report.Cancelled)
                validation.Add("probe-failed", "A successful completed probe is required.");
            else
            {
                if (report.Fingerprint != Candidate.Fingerprint)
                    validation.Add("stale-source", "Probe source fingerprint does not match candidate.");
                if (report.ProfileRevision != Candidate.Revision || report.ProfileDigest != RigProbeRunner.ProfileDigest(Candidate))
                    validation.Add("stale-profile", "Candidate changed after probing.");
                var current = limits != null ? limits.Capture() : RigQualitySnapshot.Default;
                if (report.Attempts < 12)
                    validation.Add("incomplete-probes", "Complete four-chain probe and versioned limits are required.");
                if (report.QualityVersion != current.Version || report.QualityDigest != current.Signature)
                    validation.Add("stale-limits", "The quality version or values changed after probing.");
                if (report.MaxSegmentRelativeError > current.RelativeSegmentError || report.MaxContactRelativeError > current.RelativeContactError)
                    validation.Add("quality-failed", "Measured errors exceed the current frozen limits.");
            }
            validated = validation.Valid ? report : null;
            validatedLimits = limits;
            explicitLimits = limits != null;
            return validation;
        }
        public RigDefinition Accept(string reviewNote)
        {
            EnsureOpen();
            if (string.IsNullOrWhiteSpace(reviewNote))
                throw new InvalidOperationException("Explicit review note is required.");
            var report = validated;
            var limits = validatedLimits;
            if (explicitLimits && limits == null)
                throw new InvalidOperationException("The validated quality asset no longer exists.");
            if (!Validate(report, limits).Valid)
                throw new InvalidOperationException("Current successful probes are required before accepting.");
            ReviewNote = reviewNote;
            var result = UnityEngine.Object.Instantiate(Candidate);
            result.name = Accepted.name + " Revision " + Candidate.Revision;
            return result;
        }
        public void Discard()
        {
            if (disposed)
                return;
            disposed = true;
            UnityEngine.Object.DestroyImmediate(Candidate);
        }
        public void Dispose() => Discard();
        private void EnsureOpen()
        {
            if (disposed)
                throw new ObjectDisposedException(nameof(RigProfileTransaction));
        }
    }
}
