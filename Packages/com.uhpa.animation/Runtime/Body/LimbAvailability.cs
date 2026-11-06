using System;
namespace UHPA.Body
{
    [Flags]
    public enum LimbAvailability
    {
        None = 0, LeftArm = 1, RightArm = 2, LeftLeg = 4, RightLeg = 8, All = 15
    }
}
