using System;
namespace UHPA.Locomotion
{
    /// <summary>Immutable clinical surface envelope. Height is measured along locomotion up from the input ground plane, in minimum leg reaches. Default(struct) is invalid; Flat preserves the original common-plane contract.</summary>
    public readonly struct SurfaceContactPolicy
    {
        public bool IsValid {get;}
        public float MaxNormalTiltDegrees {get;}
        public float MaxHeightFraction {get;}
        public bool AllowsIndependentPlanes => MaxNormalTiltDegrees>0||MaxHeightFraction>0;
        public static SurfaceContactPolicy Flat => new SurfaceContactPolicy(0,0);
        public SurfaceContactPolicy(float maxNormalTiltDegrees,float maxHeightFraction)
        {
            if(!GaitMath.Finite(maxNormalTiltDegrees)||maxNormalTiltDegrees<0||maxNormalTiltDegrees>=90)throw new ArgumentOutOfRangeException(nameof(maxNormalTiltDegrees));
            if(!GaitMath.Finite(maxHeightFraction)||maxHeightFraction<0||maxHeightFraction>1)throw new ArgumentOutOfRangeException(nameof(maxHeightFraction));
            IsValid=true;MaxNormalTiltDegrees=maxNormalTiltDegrees;MaxHeightFraction=maxHeightFraction;
        }
    }
}
