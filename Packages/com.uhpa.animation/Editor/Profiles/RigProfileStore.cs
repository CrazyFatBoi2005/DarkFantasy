using System;
using UHPA.Anatomy;
namespace UHPA.Editor.Profiles
{
    public static class RigProfileStore
    {
        public static RigProfileTransaction BeginCandidate(RigDefinition acceptedProfile)
        {
            if (acceptedProfile == null)
                throw new ArgumentNullException(nameof(acceptedProfile));
            return new RigProfileTransaction(acceptedProfile);
        }
    }
}
