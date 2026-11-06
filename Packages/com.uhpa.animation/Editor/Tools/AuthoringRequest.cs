using System;
namespace UHPA.Editor.Tools
{
    [Serializable]
    public sealed class AuthoringRequest
    {
        public string SourceAssetPath, CandidateProfilePath;
        public int AttemptBudget = 12;
    }
}
