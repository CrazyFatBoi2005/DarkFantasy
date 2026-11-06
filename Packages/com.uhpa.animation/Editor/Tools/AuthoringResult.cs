using System;
using System.Collections.Generic;
namespace UHPA.Editor.Tools
{
    [Serializable]
    public sealed class AuthoringResult
    {
        public string OperationId = Guid.NewGuid().ToString("N");
        public bool Success; public string Status = "rejected", NextOperation = "inspect-diagnostics"; public int Attempts;
        public List<string> CheckedInputs = new List<string>(), Diagnostics = new List<string>(), ReportPaths = new List<string>();
    }
}
