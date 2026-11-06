using System;
using System.Collections.Generic;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Editor.Analysis
{
    [Serializable]
    public sealed class RigBoneEvidence
    {
        public string Path, ParentPath, Name, GeometrySource;
        public Vector3 BindPosition, Scale;
        public Quaternion BindRotation;
    }
    [Serializable]
    public sealed class RigRoleCandidate
    {
        public BoneRole Role; public string Path, Evidence; public float Confidence;
    }
    [Serializable]
    public sealed class RigAnalysisReport
    {
        public string SourceAssetPath, Fingerprint; public bool HasHumanoidAvatar;
        public List<RigBoneEvidence> Bones = new List<RigBoneEvidence>();
        public List<RigRoleCandidate> Candidates = new List<RigRoleCandidate>();
        public List<RigValidationIssue> Issues = new List<RigValidationIssue>();
    }
}
