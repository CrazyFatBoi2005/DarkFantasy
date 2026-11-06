using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
namespace UHPA.Editor.Profiles
{
    [Serializable]
    public sealed class RigProfileReview
    {
        public string AcceptedFingerprint, CandidateFingerprint;
        public List<string> Changes = new List<string>();
        public static RigProfileReview Compare(RigDefinition accepted, RigDefinition candidate)
        {
            if (accepted == null || candidate == null)
                throw new ArgumentNullException();
            var review = new RigProfileReview { AcceptedFingerprint = accepted.Fingerprint, CandidateFingerprint = candidate.Fingerprint };
            foreach (var bone in candidate.Bones)
            {
                var previous = accepted.Bones.FirstOrDefault(b => b.Role == bone.Role);
                if (previous == null)
                    review.Changes.Add("Added " + bone.Role + ": " + bone.Path);
                else if (UnityEngine.JsonUtility.ToJson(previous) != UnityEngine.JsonUtility.ToJson(bone))
                    review.Changes.Add("Changed " + bone.Role + ": " + previous.Path + " → " + bone.Path);
            }
            foreach (var bone in accepted.Bones)
                if (!candidate.Bones.Any(b => b.Role == bone.Role))
                    review.Changes.Add("Removed " + bone.Role);
            if (accepted.Fingerprint != candidate.Fingerprint)
                review.Changes.Add("Source fingerprint changed; revalidation required.");
            return review;
        }
    }
}
