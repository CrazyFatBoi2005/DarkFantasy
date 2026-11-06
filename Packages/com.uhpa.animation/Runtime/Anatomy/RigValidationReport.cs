using System;
using System.Collections.Generic;
using System.Linq;
namespace UHPA.Anatomy
{
    [Serializable]
    public sealed class RigValidationIssue
    {
        public string Code, Message, Path; public BoneRole Role; public bool IsError;
        public RigValidationIssue(string code, string message, BoneRole role = BoneRole.Hips, string path = "", bool error = true)
        {
            Code = code;
            Message = message;
            Role = role;
            Path = path;
            IsError = error;
        }
    }
    [Serializable]
    public sealed class RigValidationReport
    {
        public List<RigValidationIssue> Issues = new List<RigValidationIssue>();
        public bool Valid => Issues.All(i => !i.IsError);
        public void Add(string code, string message, BoneRole role = BoneRole.Hips, string path = "", bool error = true) => Issues.Add(new RigValidationIssue(code, message, role, path, error));
    }
}
