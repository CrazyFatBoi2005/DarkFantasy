using UHPA.Editor.Calibration;
using UHPA.Diagnostics;
using UnityEngine;
namespace UHPA.Editor.Tools
{
    public sealed class RigAuthoringRecord : ScriptableObject
    {
        [SerializeField] private string sourceAssetPath, candidatePath, acceptedPath, reviewNote, operationId;
        [SerializeField] private RigProbeReport report;
        [SerializeField] private RigQualityLimits limits;
        [SerializeField] private bool requiresExplicitLimits;
        public string SourceAssetPath => sourceAssetPath;
        public string CandidatePath => candidatePath;
        public string AcceptedPath => acceptedPath;
        public string ReviewNote => reviewNote;
        public RigProbeReport Report => report;
        public RigQualityLimits Limits => limits;
        public bool RequiresExplicitLimits => requiresExplicitLimits;
        public void RecordProbe(string source, string candidate, RigProbeReport value, string id, RigQualityLimits currentLimits = null)
        {
            sourceAssetPath = source;
            candidatePath = candidate;
            report = value;
            limits = currentLimits;
            requiresExplicitLimits = currentLimits != null;
            operationId = id;
            acceptedPath = null;
            reviewNote = null;
        }
        public void RecordAcceptance(string path, string note)
        {
            acceptedPath = path;
            reviewNote = note;
        }
    }
}
